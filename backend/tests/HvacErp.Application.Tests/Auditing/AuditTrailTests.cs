using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using HvacErp.Application.Common;
using HvacErp.Application.Tests.Support;
using HvacErp.Domain.Entities;
using HvacErp.Domain.Enums;
using HvacErp.Infrastructure.Persistence;
using HvacErp.Infrastructure.Persistence.Auditing;

namespace HvacErp.Application.Tests.Auditing;

/// <summary>
/// The audit trail as the context writes it: one entry per saved change to an audited row, naming the
/// caller, the row and the changed columns — values for prices, roles and settings, only the fact of a
/// change for a customer's identity, free text about their home, secrets and documents.
/// </summary>
public class AuditTrailTests
{
    private static readonly Guid AnnaId = Guid.Parse("00000000-0000-0000-0000-00000000000a");
    private readonly string _database = $"audit-{Guid.NewGuid():N}";
    private readonly FakeCurrentUser _anna = new("anna@example.com", AnnaId.ToString(), UserRole.Admin);

    private AppDbContext Context(ICurrentUser? actor = null, ITenantContext? tenant = null) =>
        TestDb.Create(tenant, _database, actor ?? _anna);

    private static List<AuditEntry> Entries(AppDbContext db) =>
        [.. db.AuditEntries.AsNoTracking().OrderBy(e => e.Id)];

    private static Dictionary<string, JsonElement> Fields(AuditEntry entry) =>
        JsonDocument.Parse(entry.Changes).RootElement.EnumerateArray()
            .ToDictionary(c => c.GetProperty("field").GetString()!, c => c.Clone());

    [Fact]
    public async Task Creating_a_row_records_who_which_row_and_its_values()
    {
        await using var db = Context();
        var price = new ServiceItem { Code = "LABOUR", Name = "Labour", Price = 40m };
        db.ServiceItems.Add(price);
        await db.SaveChangesAsync();

        var entry = Assert.Single(Entries(db));
        Assert.Equal((AuditAction.Created, nameof(ServiceItem), price.Id.ToString()), (entry.Action, entry.EntityType, entry.EntityId));
        Assert.Equal((Tenant.DefaultId, AnnaId, "anna@example.com"), (entry.TenantId, entry.UserId, entry.UserName));
        Assert.True(entry.At > DateTime.UtcNow.AddMinutes(-1) && entry.At.Kind == DateTimeKind.Utc);

        var fields = Fields(entry);
        Assert.Equal(40m, fields["price"].GetProperty("new").GetDecimal());
        Assert.Equal("LABOUR", fields["code"].GetProperty("new").GetString());
        Assert.False(fields["price"].TryGetProperty("old", out _));
        // Empty values, the key and the tenant are not written down.
        Assert.DoesNotContain("description", fields.Keys);
        Assert.DoesNotContain("id", fields.Keys);
        Assert.DoesNotContain("tenantId", fields.Keys);
    }

    [Fact]
    public async Task A_price_change_records_the_old_and_the_new_value_and_nothing_else()
    {
        await using (var setup = Context())
        {
            setup.ServiceItems.Add(new ServiceItem { Code = "LABOUR", Name = "Labour", Price = 40m });
            await setup.SaveChangesAsync();
        }

        await using var db = Context();
        var item = await db.ServiceItems.SingleAsync();
        item.Price = 45m;
        item.Name = "Labour";
        await db.SaveChangesAsync();

        var entry = Entries(db)[^1];
        Assert.Equal(AuditAction.Updated, entry.Action);
        var change = Assert.Single(Fields(entry)).Value;
        Assert.Equal(("price", 40m, 45m),
            (change.GetProperty("field").GetString(), change.GetProperty("old").GetDecimal(), change.GetProperty("new").GetDecimal()));
    }

    [Fact]
    public async Task A_save_that_changes_no_recorded_value_writes_no_entry()
    {
        await using var db = Context();
        var quote = new Quote { Client = new Client { Code = "C1", FullName = "Mario Rossi" }, Number = 1 };
        db.Quotes.Add(quote);
        await db.SaveChangesAsync();
        var before = Entries(db).Count;

        quote.FinalPrice = quote.FinalPrice;
        quote.PdfPath = "quotes/1/quote.pdf"; // a regenerated document: not recorded
        await db.SaveChangesAsync();

        Assert.Equal(before, Entries(db).Count);
    }

    [Fact]
    public async Task Deleting_a_row_records_its_last_values()
    {
        await using (var setup = Context())
        {
            setup.ExtraTypes.Add(new ExtraType { Code = "LIFT", Label = "Lift", DefaultPrice = 120m });
            await setup.SaveChangesAsync();
        }

        await using var db = Context();
        var extra = await db.ExtraTypes.SingleAsync();
        db.ExtraTypes.Remove(extra);
        await db.SaveChangesAsync();

        var entry = Entries(db)[^1];
        Assert.Equal((AuditAction.Deleted, nameof(ExtraType), extra.Id.ToString()), (entry.Action, entry.EntityType, entry.EntityId));
        var fields = Fields(entry);
        Assert.Equal(120m, fields["defaultPrice"].GetProperty("old").GetDecimal());
        Assert.False(fields["defaultPrice"].TryGetProperty("new", out _));
    }

    [Fact]
    public async Task A_customers_identity_is_recorded_as_changed_without_its_values()
    {
        await using (var setup = Context())
        {
            setup.Clients.Add(new Client { Code = "C1", FullName = "Mario Rossi", Phone = "02 123", TaxCode = "RSSMRA80A01F205X" });
            await setup.SaveChangesAsync();
        }

        await using var db = Context();
        var client = await db.Clients.SingleAsync();
        client.FullName = "Mario Bianchi";
        client.Email = "mario@example.com";
        client.Code = "C2";
        await db.SaveChangesAsync();

        var entries = Entries(db);
        Assert.All(entries, e => Assert.DoesNotContain("Mario", e.Changes));
        Assert.All(entries, e => Assert.DoesNotContain("RSSMRA", e.Changes));
        Assert.All(entries, e => Assert.DoesNotContain("02 123", e.Changes));

        var created = Fields(entries[0]);
        Assert.False(created["fullName"].GetProperty("recorded").GetBoolean());
        Assert.False(created["taxCode"].GetProperty("recorded").GetBoolean());
        Assert.DoesNotContain("email", created.Keys); // nothing held, nothing to say

        var updated = Fields(entries[1]);
        Assert.Equal(["code", "email", "fullName"], updated.Keys.Order());
        Assert.False(updated["email"].GetProperty("recorded").GetBoolean());
        Assert.Equal(("C1", "C2"), (updated["code"].GetProperty("old").GetString(), updated["code"].GetProperty("new").GetString()));
    }

    [Fact]
    public async Task An_api_key_never_reaches_the_audit_trail()
    {
        await using var db = Context();
        TestDb.EnsureTenant(db);
        db.TenantErpConnections.Add(new TenantErpConnection
        {
            Provider = "Http", Enabled = false, BaseUrl = "https://erp.example.com/api", ApiKeyHeader = "X-Api-Key", ApiKeyProtected = "cipher-1",
        });
        await db.SaveChangesAsync();
        var connection = await db.TenantErpConnections.SingleAsync();
        connection.ApiKeyProtected = "cipher-2";
        connection.Enabled = true;
        await db.SaveChangesAsync();

        var entries = Entries(db).Where(e => e.EntityType == nameof(TenantErpConnection)).ToList();
        Assert.Equal(2, entries.Count);
        Assert.All(entries, e => Assert.DoesNotContain("cipher", e.Changes));
        var updated = Fields(entries[1]);
        Assert.False(updated["apiKeyProtected"].GetProperty("recorded").GetBoolean());
        Assert.True(updated["enabled"].GetProperty("new").GetBoolean());
    }

    [Fact]
    public async Task A_role_change_names_who_made_it()
    {
        await using (var setup = Context())
        {
            setup.TenantMemberships.Add(new TenantMembership { UserId = Guid.NewGuid(), Role = UserRole.Sales, AllStores = true });
            await setup.SaveChangesAsync();
        }

        await using var db = Context();
        var membership = await db.TenantMemberships.SingleAsync();
        membership.Role = UserRole.Admin;
        await db.SaveChangesAsync();

        var entry = Entries(db)[^1];
        Assert.Equal((nameof(TenantMembership), "anna@example.com"), (entry.EntityType, entry.UserName));
        var role = Fields(entry)["role"];
        Assert.Equal(("Sales", "Admin"), (role.GetProperty("old").GetString(), role.GetProperty("new").GetString()));
    }

    [Fact]
    public async Task A_composite_key_joins_its_parts()
    {
        await using var db = Context();
        var membership = new TenantMembership { UserId = Guid.NewGuid(), Role = UserRole.Sales };
        db.TenantMemberships.Add(membership);
        db.Stores.Add(new Store { Id = 7, Name = "Second shop" });
        await db.SaveChangesAsync();

        db.StoreAccesses.Add(new StoreAccess { Membership = membership, StoreId = 7 });
        await db.SaveChangesAsync();

        var entry = Entries(db).Single(e => e.EntityType == nameof(StoreAccess));
        Assert.Equal($"{membership.Id}:7", entry.EntityId);
    }

    [Fact]
    public async Task Rows_outside_the_policy_are_not_audited()
    {
        await using var db = Context();
        var quote = new Quote { Client = new Client { Code = "C1", FullName = "Mario Rossi" }, Number = 1 };
        db.Quotes.Add(quote);
        await db.SaveChangesAsync();
        var before = Entries(db).Count;

        db.QuoteStatusEvents.Add(new QuoteStatusEvent { Quote = quote, Status = QuoteStatusCodes.Draft });
        db.QuoteAttachments.Add(new QuoteAttachment { Quote = quote, FileName = "photo.jpg", FilePath = "quotes/1/photo.jpg" });
        await db.SaveChangesAsync();

        Assert.Equal(before, Entries(db).Count);
    }

    [Fact]
    public async Task Work_without_a_caller_is_recorded_without_a_name()
    {
        await using var db = TestDb.Create(databaseName: _database, actor: new FakeCurrentUser(name: null, id: null, role: null));
        db.Installers.Add(new Installer { Name = "Zeno" });
        await db.SaveChangesAsync();

        var entry = Assert.Single(Entries(db));
        Assert.Equal((null, null), (entry.UserId, entry.UserName));
    }

    [Fact]
    public async Task The_system_context_records_each_row_under_its_own_tenant()
    {
        await using var db = Context();
        using (db.AsSystem())
        {
            db.Installers.AddRange(new Installer { TenantId = 1, Name = "Zeno" }, new Installer { TenantId = 2, Name = "Ugo" });
            await db.SaveChangesAsync();

            Assert.Equal([1, 2], db.AuditEntries.AsNoTracking().Select(e => e.TenantId).Order().ToList());
        }

        // As tenant 1, the other company's entry is out of sight like any of its rows.
        Assert.Single(Entries(db));
    }

    [Fact]
    public async Task A_context_with_the_audit_off_writes_nothing()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(_database).AddInterceptors(TestDb.Audit).Options;
        await using var db = new AppDbContext(options, TestDb.DefaultTenant, _anna) { AuditEnabled = false };
        db.Installers.Add(new Installer { Name = "Zeno" });
        await db.SaveChangesAsync();

        Assert.Empty(Entries(db));
    }

    [Fact]
    public async Task Audit_entries_cannot_be_changed_or_deleted()
    {
        await using var db = Context();
        db.Installers.Add(new Installer { Name = "Zeno" });
        await db.SaveChangesAsync();
        var entry = await db.AuditEntries.SingleAsync();

        entry.UserName = "someone else";
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());

        db.Entry(entry).State = EntityState.Unchanged;
        db.AuditEntries.Remove(entry);
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task The_synchronous_save_is_audited_too()
    {
        await using var db = Context();
        db.Operators.Add(new Operator { Code = "OP1", Name = "Desk", Email = "desk@example.com" });
        db.SaveChanges();

        var fields = Fields(Assert.Single(Entries(db)));
        Assert.Equal("OP1", fields["code"].GetProperty("new").GetString());
        Assert.False(fields["email"].GetProperty("recorded").GetBoolean());
    }

    [Fact]
    public void Every_audited_entity_is_in_the_model_and_names_real_properties()
    {
        using var db = Context();
        foreach (var audited in AuditPolicy.All)
        {
            var entity = db.Model.FindEntityType(audited.Type);
            Assert.NotNull(entity);
            Assert.True(typeof(ITenantOwned).IsAssignableFrom(audited.Type), $"{audited.Type.Name} must be tenant-owned to be audited.");
            foreach (var property in audited.NotRecorded.Concat(audited.Ignored.Except(["CreatedAt", "UpdatedAt", "UpdatedBy"])))
            {
                Assert.True(entity.FindProperty(property) is not null, $"{audited.Type.Name}.{property} does not exist.");
            }
        }
    }
}
