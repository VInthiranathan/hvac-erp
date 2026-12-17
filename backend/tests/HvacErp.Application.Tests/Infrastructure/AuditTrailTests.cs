using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using HvacErp.Application.Tests.Support;
using HvacErp.Domain.Entities;
using HvacErp.Domain.Enums;
using HvacErp.Infrastructure.Persistence;

namespace HvacErp.Application.Tests.Infrastructure;

/// <summary>
/// What a save writes to the audit log: who changed which audited record, when, and the columns
/// that changed — never a secret, never anything when nobody is behind the save.
/// </summary>
public class AuditTrailTests
{
    private static readonly FakeCurrentUser Admin = new("admin@example.com", "user-admin", UserRole.Admin);

    private static AppDbContext Context(string database, bool asUser = true) =>
        TestDb.Create(databaseName: database, user: asUser ? Admin : null);

    private static string NewDatabase() => $"audit-{Guid.NewGuid():N}";

    private static async Task<List<AuditEntry>> LogAsync(string database)
    {
        await using var db = Context(database, asUser: false);
        // Every company's entries: one test files an entry under another company.
        return await db.AuditEntries.IgnoreQueryFilters().OrderBy(e => e.Id).ToListAsync();
    }

    private static JsonElement Changes(AuditEntry entry) => JsonDocument.Parse(entry.Changes).RootElement;

    [Fact]
    public async Task A_price_change_records_who_when_which_record_and_the_old_and_new_value()
    {
        var database = NewDatabase();
        int itemId;
        await using (var seed = Context(database, asUser: false))
        {
            var item = new ServiceItem { Code = "survey", Name = "Survey", Price = 50m };
            seed.ServiceItems.Add(item);
            await seed.SaveChangesAsync();
            itemId = item.Id;
        }

        var before = DateTime.UtcNow;
        await using (var db = Context(database))
        {
            var item = await db.ServiceItems.SingleAsync();
            item.Price = 65m;
            await db.SaveChangesAsync();
        }

        var entry = Assert.Single(await LogAsync(database));
        Assert.Equal((Tenant.DefaultId, nameof(ServiceItem), itemId.ToString(), AuditActions.Updated), (entry.TenantId, entry.Entity, entry.EntityKey, entry.Action));
        Assert.Equal(("user-admin", "admin@example.com"), (entry.UserId, entry.UserName));
        Assert.InRange(entry.At, before, DateTime.UtcNow);

        var price = Changes(entry).GetProperty("Price");
        Assert.Equal(50m, price.GetProperty("old").GetDecimal());
        Assert.Equal(65m, price.GetProperty("new").GetDecimal());
        // Only what changed.
        Assert.Single(Changes(entry).EnumerateObject());
    }

    [Fact]
    public async Task New_records_are_logged_with_the_keys_the_database_gave_them()
    {
        var database = NewDatabase();
        int memberId;
        await using (var db = Context(database))
        {
            // Two new rows, one referring to the other: both keys are known only after the insert.
            var member = new TenantMembership { UserId = Guid.NewGuid(), Role = UserRole.Sales };
            member.Stores.Add(new StoreAccess { StoreId = Store.DefaultId });
            db.TenantMemberships.Add(member);
            await db.SaveChangesAsync();
            memberId = member.Id;
        }

        var log = await LogAsync(database);
        var created = log.Single(e => e.Entity == nameof(TenantMembership));
        Assert.Equal((memberId.ToString(), AuditActions.Created), (created.EntityKey, created.Action));
        Assert.Equal("Sales", Changes(created).GetProperty("Role").GetProperty("new").GetString());

        var access = log.Single(e => e.Entity == nameof(StoreAccess));
        Assert.Equal($"{memberId},{Store.DefaultId}", access.EntityKey);
        Assert.True(memberId > 0);
    }

    [Fact]
    public async Task A_secret_is_recorded_as_changed_but_never_copied()
    {
        var database = NewDatabase();
        await using (var db = Context(database))
        {
            db.TenantErpConnections.Add(new TenantErpConnection
            {
                BaseUrl = "https://erp.example.com",
                ApiKeyProtected = "ciphertext-of-the-key",
                UpdatedBy = "admin@example.com",
            });
            await db.SaveChangesAsync();
        }

        var entry = Assert.Single(await LogAsync(database));
        Assert.DoesNotContain("ciphertext-of-the-key", entry.Changes);
        Assert.True(Changes(entry).GetProperty(nameof(TenantErpConnection.ApiKeyProtected)).GetProperty("changed").GetBoolean());
        Assert.Equal("https://erp.example.com", Changes(entry).GetProperty("BaseUrl").GetProperty("new").GetString());
        // The save stamp is the entry's own who / when.
        Assert.False(Changes(entry).TryGetProperty(nameof(TenantErpConnection.UpdatedBy), out _));
    }

    [Fact]
    public async Task A_business_record_is_logged_when_deleted_not_on_every_edit()
    {
        var database = NewDatabase();
        await using (var db = Context(database))
        {
            var client = new Client { Code = "C1", FullName = "Client One" };
            db.Clients.Add(client);
            await db.SaveChangesAsync();
            db.Quotes.Add(new Quote { Number = 7, ClientId = client.Id });
            await db.SaveChangesAsync();
        }
        await using (var db = Context(database))
        {
            var quote = await db.Quotes.SingleAsync();
            quote.ManualDiscount = 10m;
            await db.SaveChangesAsync();
            db.Quotes.Remove(quote);
            await db.SaveChangesAsync();
        }

        var quotes = (await LogAsync(database)).Where(e => e.Entity == nameof(Quote)).ToList();
        var deleted = Assert.Single(quotes);
        Assert.Equal(AuditActions.Deleted, deleted.Action);
        Assert.Equal(7, Changes(deleted).GetProperty("Number").GetProperty("old").GetInt32());
        Assert.False(Changes(deleted).TryGetProperty("Number", out var number) && number.TryGetProperty("new", out _));
    }

    [Fact]
    public async Task Nothing_is_logged_without_a_person_behind_the_save_or_without_a_real_change()
    {
        var database = NewDatabase();
        await using (var seed = Context(database, asUser: false))
        {
            seed.ServiceItems.Add(new ServiceItem { Code = "survey", Name = "Survey", Price = 50m });
            await seed.SaveChangesAsync();
        }
        await using (var db = Context(database))
        {
            var item = await db.ServiceItems.SingleAsync();
            item.Price = 50m; // the same value
            db.Entry(item).Property(i => i.Price).IsModified = true;
            await db.SaveChangesAsync();
        }

        Assert.Empty(await LogAsync(database));
    }

    [Fact]
    public async Task A_company_row_is_filed_under_that_company()
    {
        var database = NewDatabase();
        await using (var seed = Context(database, asUser: false))
        {
            seed.Tenants.Add(new Tenant { Id = 5, Name = "Other" });
            await seed.SaveChangesAsync();
        }
        await using (var db = Context(database))
        {
            var tenant = await db.Tenants.SingleAsync(t => t.Id == 5);
            tenant.IsActive = false;
            await db.SaveChangesAsync();
        }

        var entry = Assert.Single(await LogAsync(database));
        Assert.Equal((5, nameof(Tenant), "5"), (entry.TenantId, entry.Entity, entry.EntityKey));
    }

    [Fact]
    public async Task Records_that_are_not_audited_write_nothing()
    {
        var database = NewDatabase();
        await using (var db = Context(database))
        {
            db.VatOptions.Add(new VatOption { Code = "X", Label = "X", BlendShape = VatBlendShapes.None, MachinesMultiplier = 1m, InstallationMultiplier = 1m });
            await db.SaveChangesAsync();
        }

        Assert.Empty(await LogAsync(database));
    }
}
