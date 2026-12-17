using Microsoft.Extensions.Logging.Abstractions;
using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using HvacErp.Application.Common;
using HvacErp.Application.Erp;
using HvacErp.Application.Tests.Support;
using HvacErp.Domain.Entities;
using HvacErp.Domain.Enums;
using HvacErp.Infrastructure.Erp;
using HvacErp.Infrastructure.Persistence;
using HvacErp.Infrastructure.Persistence.Seed;

namespace HvacErp.Application.Tests.Infrastructure;

// The only values interpolated into SQL in this file are the test's own constants.
#pragma warning disable EF1002

/// <summary>
/// The ERP outbox with more than one sender, on a real Postgres (row locks do not exist in the
/// in-memory provider): two API instances never push the same order, and a manual send never pushes
/// one the worker is pushing. Runs only when <c>POSTGRES_TEST_CONNECTION</c> is set.
/// </summary>
public class ErpExportClaimsPostgresTests
{
    private const int Orders = 12;
    private static readonly string? Server = Environment.GetEnvironmentVariable("POSTGRES_TEST_CONNECTION");

    private static AppDbContext Open(string database, ITenantContext? tenant = null) =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql($"{Server};Database={database}")
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(TestDb.Audit)
            .Options, tenant ?? TestDb.DefaultTenant);

    [Fact]
    public async Task Two_instances_share_the_due_orders_and_never_push_one_twice()
    {
        if (Server is null) return;

        var database = await CreateDatabaseWithDueExportsAsync();
        var connector = new RecordingConnector(holdFirstPushForASecondOne: true);
        try
        {
            // Two "instances": separate connections running the worker's batch at the same time.
            var attempted = await Task.WhenAll(Enumerable.Range(0, 2).Select(async _ =>
            {
                await using var db = Open(database);
                using var system = db.AsSystem();
                return await Service(db, connector).ProcessDueAsync(batchSize: Orders);
            }));

            Assert.Equal(Orders, attempted.Sum());
            Assert.All(attempted, count => Assert.True(count > 0)); // both instances took part
            Assert.Equal(Orders, connector.Pushed.Count);
            Assert.Equal(Orders, connector.Pushed.Distinct().Count());

            await using var check = Open(database);
            using var all = check.AsSystem();
            Assert.Equal(Orders, await check.ErpOrderExports.CountAsync(e => e.Status == ErpExportStatuses.Sent && e.Attempts == 1));
        }
        finally
        {
            await DropAsync(database);
        }
    }

    [Fact]
    public async Task A_manual_send_does_not_push_an_order_the_worker_is_pushing()
    {
        if (Server is null) return;

        var database = await CreateDatabaseWithDueExportsAsync();
        var connector = new RecordingConnector(holdFirstPushForASecondOne: false);
        try
        {
            int quoteId;
            await using (var worker = Open(database))
            using (worker.AsSystem())
            {
                await using var held = await new ErpExportClaims(worker).NextDueAsync(DateTime.UtcNow);
                Assert.NotNull(held);
                quoteId = held.Export.QuoteId;

                await using var user = Open(database);
                await Assert.ThrowsAsync<ConflictException>(() => Service(user, connector).SendNowAsync(quoteId));
                Assert.Empty(connector.Pushed);
                // Released below without completing: nothing changes.
            }

            await using var later = Open(database);
            var sent = await Service(later, connector).SendNowAsync(quoteId);

            Assert.Equal((ErpExportStatuses.Sent, 1), (sent.Status, sent.Attempts));
            Assert.Equal([$"quote-{quoteId}"], connector.Pushed);
        }
        finally
        {
            await DropAsync(database);
        }
    }

    [Fact]
    public async Task The_admin_list_and_a_retry_of_failed_exports_run_on_postgres()
    {
        if (Server is null) return;

        var database = await CreateDatabaseWithDueExportsAsync();
        try
        {
            await using (var setup = Open(database))
            {
                await setup.Database.ExecuteSqlRawAsync(
                    "UPDATE erp_order_exports SET status = 'Failed', attempts = 8, last_error = 'rejected' WHERE quote_id IN (SELECT id FROM quotes WHERE number <= 3)");
            }

            await using var db = Open(database);
            var admin = new ErpExportService(db, new ErpExportClaims(db), new ErpConnections(db, TestSecrets.Protector()),
                new Resolver(new RecordingConnector(false)), new FakeCurrentUser(role: UserRole.Admin), TimeProvider.System,
                NullLogger<ErpExportService>.Instance);

            var failed = await admin.GetListAsync(ErpExportStatuses.Failed);
            Assert.Equal((3, Orders - 3), (failed.Failed, failed.Pending));
            Assert.Equal(["3/1", "2/1", "1/1"], failed.Items.Select(i => i.QuoteNumber));
            Assert.All(failed.Items, i => Assert.Equal("Outbox client", i.ClientName));

            var everyQuote = (await admin.GetListAsync(null)).Items.Select(i => i.QuoteId).ToList();
            Assert.Equal(3, (await admin.RetryAsync(everyQuote)).Requeued);
            Assert.Equal(0, (await admin.GetListAsync(null)).Failed);
        }
        finally
        {
            await DropAsync(database);
        }
    }

    [Fact]
    public async Task Two_instances_share_the_status_reads_and_skip_final_or_old_orders()
    {
        if (Server is null) return;

        var database = await CreateDatabaseWithDueExportsAsync();
        var connector = new RecordingConnector(holdFirstPushForASecondOne: true);
        try
        {
            // Every order sent; 1 is invoiced and 2 was sent long ago (both never read again);
            // 3 was read a minute ago (not due); 4 was read an hour ago (due, after never-read ones).
            await using (var setup = Open(database))
            {
                await setup.Database.ExecuteSqlRawAsync("""
                    UPDATE erp_order_exports e SET status = 'Sent', attempts = 1, sent_at = now() - interval '1 day',
                        erp_order_number = 'ERP-' || q.number
                    FROM quotes q WHERE q.id = e.quote_id;
                    UPDATE erp_order_exports e SET erp_state = 'Invoiced', invoice_number = 'FT-1'
                    FROM quotes q WHERE q.id = e.quote_id AND q.number = 1;
                    UPDATE erp_order_exports e SET sent_at = now() - interval '400 days'
                    FROM quotes q WHERE q.id = e.quote_id AND q.number = 2;
                    UPDATE erp_order_exports e SET erp_state = 'Open', erp_checked_at = now() - interval '1 minute'
                    FROM quotes q WHERE q.id = e.quote_id AND q.number = 3;
                    UPDATE erp_order_exports e SET erp_state = 'Open', erp_checked_at = now() - interval '1 hour'
                    FROM quotes q WHERE q.id = e.quote_id AND q.number = 4;
                    """);
            }

            var every = TimeSpan.FromMinutes(15);
            var window = TimeSpan.FromDays(180);
            var asked = await Task.WhenAll(Enumerable.Range(0, 2).Select(async _ =>
            {
                await using var db = Open(database);
                using var system = db.AsSystem();
                return await Service(db, connector).RefreshStatusesAsync(every, window, batchSize: Orders);
            }));

            var due = Orders - 3;
            Assert.Equal(due, asked.Sum());
            Assert.All(asked, count => Assert.True(count > 0)); // both instances took part
            Assert.Equal(due, connector.StatusReads.Distinct().Count());
            Assert.DoesNotContain("ERP-1", connector.StatusReads);
            Assert.DoesNotContain("ERP-2", connector.StatusReads);
            Assert.DoesNotContain("ERP-3", connector.StatusReads);

            await using var check = Open(database);
            using var all = check.AsSystem();
            Assert.Equal(due, await check.ErpOrderExports.CountAsync(e => e.ErpState == ErpOrderStates.InProgress && e.ErpStateChangedAt != null));
            await Assert.ThrowsAsync<DbUpdateException>(async () =>
            {
                var export = await check.ErpOrderExports.FirstAsync();
                export.ErpState = "Shipped"; // not a neutral state: the check constraint refuses it
                await check.SaveChangesAsync();
            });
        }
        finally
        {
            await DropAsync(database);
        }
    }

    [Fact]
    public async Task The_worker_leaves_the_orders_of_a_paused_or_suspended_company_waiting()
    {
        if (Server is null) return;

        var database = await CreateDatabaseWithDueExportsAsync();
        try
        {
            await using (var setup = Open(database))
            {
                await setup.Database.ExecuteSqlRawAsync("UPDATE tenant_erp_connections SET enabled = false");
            }

            var connector = new RecordingConnector(holdFirstPushForASecondOne: false);
            await using (var db = Open(database))
            using (db.AsSystem())
            {
                Assert.False(await new ErpConnections(db, TestSecrets.Protector()).AnyEnabledAsync());
                Assert.Equal(0, await Service(db, connector).ProcessDueAsync(batchSize: Orders));
            }

            await using (var setup = Open(database))
            {
                await setup.Database.ExecuteSqlRawAsync("UPDATE tenant_erp_connections SET enabled = true; UPDATE tenants SET is_active = false");
            }

            await using (var db = Open(database))
            using (db.AsSystem())
            {
                Assert.Equal(0, await Service(db, connector).ProcessDueAsync(batchSize: Orders));
            }

            Assert.Empty(connector.Pushed);
        }
        finally
        {
            await DropAsync(database);
        }
    }

    private static ErpExportService Service(AppDbContext db, RecordingConnector connector) =>
        new(db, new ErpExportClaims(db), new ErpConnections(db, TestSecrets.Protector()), new Resolver(connector),
            new FakeCurrentUser(), TimeProvider.System, NullLogger<ErpExportService>.Instance);

    /// <summary>
    /// A migrated database with <see cref="Orders"/> confirmed quotes of store 1, each export due, and
    /// the company's ERP connection switched on.
    /// </summary>
    private static async Task<string> CreateDatabaseWithDueExportsAsync()
    {
        var database = $"hvac_erp_outbox_{Guid.NewGuid():N}";
        await using var db = Open(database);
        await db.Database.MigrateAsync();
        await DevDataSeeder.SeedAsync(db);
        await db.Database.ExecuteSqlRawAsync($"""
            INSERT INTO clients (tenant_id, code, full_name) VALUES (1, 'C1', 'Outbox client');
            INSERT INTO quotes (tenant_id, store_id, number, version, revision, client_id, department, created_at,
                predisposed, vat, manual_discount, machines_price, installation_price, rounding, final_price, current_status)
            SELECT 1, 1, n, 1, 0, c.id, 'Store', now(), false, 'Standard22', 0, 0, 0, 0, 0, 'Confirmed'
            FROM clients c, generate_series(1, {Orders}) AS n;
            INSERT INTO erp_order_exports (tenant_id, store_id, quote_id, connector, status, attempts, payload_json, created_at)
            SELECT 1, 1, q.id, '{RecordingConnector.ConnectorName}', 'Pending', 0,
                jsonb_build_object('externalReference', 'quote-' || q.id, 'quoteId', q.id), now() - interval '1 minute'
            FROM quotes q;
            INSERT INTO tenant_erp_connections (tenant_id, provider, enabled, base_url, api_key_header, updated_at)
            VALUES (1, '{RecordingConnector.ConnectorName}', true, 'https://erp.example.com/api', 'X-Api-Key', now());
            """);
        return database;
    }

    private static async Task DropAsync(string database)
    {
        await using var db = Open(database);
        await db.Database.EnsureDeletedAsync();
    }

    /// <summary>
    /// Records every push. Optionally holds the first push until a second one runs alongside it:
    /// that only happens if the other sender moved on to another row rather than waiting for the
    /// locked one (or pushing it too, which the distinct count catches).
    /// </summary>
    private sealed class RecordingConnector(bool holdFirstPushForASecondOne) : IErpConnector
    {
        public const string ConnectorName = "Recording";
        private readonly TaskCompletionSource _secondPushStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _started;

        public ConcurrentQueue<string> Pushed { get; } = new();
        public string Name => ConnectorName;

        public async Task<ErpPushResult> PushOrderAsync(
            ErpConnectionSettings connection, ErpOrder order, CancellationToken cancellationToken = default)
        {
            Pushed.Enqueue(order.ExternalReference);
            if (holdFirstPushForASecondOne)
            {
                if (Interlocked.Increment(ref _started) >= 2)
                {
                    _secondPushStarted.TrySetResult();
                }

                // A timeout here is a temporary failure, which leaves the export unsent and fails the test.
                await _secondPushStarted.Task.WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);
            }

            return ErpPushResult.Accepted($"ERP-{order.ExternalReference}");
        }

        public ConcurrentQueue<string> StatusReads { get; } = new();

        /// <summary>Holds the first read like the first push; every order is in progress.</summary>
        public async Task<ErpStatusResult> GetOrderStatusAsync(
            ErpConnectionSettings connection, string erpOrderNumber, CancellationToken cancellationToken = default)
        {
            StatusReads.Enqueue(erpOrderNumber);
            if (holdFirstPushForASecondOne)
            {
                if (Interlocked.Increment(ref _started) >= 2)
                {
                    _secondPushStarted.TrySetResult();
                }

                await _secondPushStarted.Task.WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);
            }

            return ErpStatusResult.Found(new ErpOrderStatus(ErpOrderStates.InProgress, "20 In production", null));
        }
    }

    private sealed class Resolver(IErpConnector connector) : IErpConnectorResolver
    {
        public IErpConnector? ByName(string name) => name == connector.Name ? connector : null;
    }
}
