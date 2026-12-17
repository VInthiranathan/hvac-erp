using HvacErp.Application.Common;
using HvacErp.Application.Dtos;
using HvacErp.Application.Services;
using HvacErp.Application.Tests.Support;
using HvacErp.Domain.Entities;
using HvacErp.Domain.Enums;
using HvacErp.Infrastructure.Persistence;

namespace HvacErp.Application.Tests.Auditing;

/// <summary>The audit trail as the Admin's viewer reads it: paged, newest first, filtered, and its changes decoded.</summary>
public class AuditServiceTests
{
    private static readonly Guid AnnaId = Guid.Parse("00000000-0000-0000-0000-00000000000a");
    private static readonly Guid BrunoId = Guid.Parse("00000000-0000-0000-0000-00000000000b");
    private static readonly DateTime Start = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);

    private readonly AppDbContext _db = TestDb.Create();
    private readonly AuditService _sut;

    public AuditServiceTests()
    {
        _sut = new AuditService(_db, new FakeCurrentUser(role: UserRole.Admin));
        for (var n = 0; n < 6; n++)
        {
            _db.AuditEntries.Add(new AuditEntry
            {
                At = Start.AddHours(n),
                UserId = n % 2 == 0 ? AnnaId : BrunoId,
                UserName = n % 2 == 0 ? "anna@example.com" : "bruno@example.com",
                EntityType = n < 3 ? nameof(Product) : nameof(TenantMembership),
                EntityId = (10 + n).ToString(),
                Action = n == 5 ? AuditAction.Deleted : AuditAction.Updated,
                Changes = n == 5
                    ? """[{"field":"role","old":"Sales"},{"field":"email","recorded":false}]"""
                    : $$"""[{"field":"price","old":{{100 + n}},"new":{{110 + n}}}]""",
            });
        }
        _db.SaveChanges();
    }

    [Fact]
    public async Task Lists_newest_first_with_the_changes_decoded()
    {
        var page = await _sut.ListAsync(new AuditListQuery());

        Assert.Equal(6, page.Total);
        Assert.Equal(["15", "14", "13", "12", "11", "10"], page.Items.Select(e => e.EntityId));

        var deleted = page.Items[0];
        Assert.Equal((AuditAction.Deleted, "bruno@example.com", BrunoId), (deleted.Action, deleted.UserName, deleted.UserId));
        Assert.Equal(("role", true, "Sales"), (deleted.Changes[0].Field, deleted.Changes[0].Recorded, deleted.Changes[0].Old!.Value.GetString()));
        Assert.Null(deleted.Changes[0].New);
        Assert.Equal(("email", false, null, null), (deleted.Changes[1].Field, deleted.Changes[1].Recorded, deleted.Changes[1].Old, deleted.Changes[1].New));

        var price = page.Items[^1].Changes.Single();
        Assert.Equal((100m, 110m), (price.Old!.Value.GetDecimal(), price.New!.Value.GetDecimal()));
    }

    [Fact]
    public async Task Filters_by_kind_of_row_row_person_action_and_time()
    {
        Assert.Equal(3, (await _sut.ListAsync(new AuditListQuery { EntityType = nameof(Product) })).Total);
        Assert.Equal("12", (await _sut.ListAsync(new AuditListQuery { EntityType = nameof(Product), EntityId = "12" })).Items.Single().EntityId);
        Assert.Equal(["14", "12", "10"], (await _sut.ListAsync(new AuditListQuery { UserId = AnnaId })).Items.Select(e => e.EntityId));
        Assert.Equal("15", (await _sut.ListAsync(new AuditListQuery { Action = AuditAction.Deleted })).Items.Single().EntityId);

        // From is inclusive, to exclusive: 09:00 up to 11:00 is the 09:00 and 10:00 entries.
        var window = await _sut.ListAsync(new AuditListQuery
        {
            From = new DateTimeOffset(Start.AddHours(1)), To = new DateTimeOffset(Start.AddHours(3)),
        });
        Assert.Equal(["12", "11"], window.Items.Select(e => e.EntityId));
    }

    [Fact]
    public async Task Searches_the_person_and_the_row_key_and_sorts_on_the_whitelist()
    {
        Assert.Equal(3, (await _sut.ListAsync(new AuditListQuery { Search = "BRUNO" })).Total);
        Assert.Equal("13", (await _sut.ListAsync(new AuditListQuery { Search = "13" })).Items.Single().EntityId);

        var oldestFirst = await _sut.ListAsync(new AuditListQuery { Sort = "at:asc", Size = 2 });
        Assert.Equal(["10", "11"], oldestFirst.Items.Select(e => e.EntityId));
        var byUser = await _sut.ListAsync(new AuditListQuery { Sort = "user" });
        Assert.Equal("anna@example.com", byUser.Items[0].UserName);

        var error = await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.ListAsync(new AuditListQuery { Sort = "changes" }));
        Assert.Contains("at, entityType, user", error.Message);
    }

    [Fact]
    public async Task A_range_that_ends_before_it_starts_is_refused()
    {
        var error = await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.ListAsync(new AuditListQuery
        {
            From = new DateTimeOffset(Start), To = new DateTimeOffset(Start),
        }));
        Assert.Contains("'to' must be after 'from'", error.Message);
    }

    [Fact]
    public async Task Only_an_admin_reads_it()
    {
        var sales = new AuditService(_db, new FakeCurrentUser(role: UserRole.Sales));
        await Assert.ThrowsAsync<ForbiddenException>(() => sales.ListAsync(new AuditListQuery()));
    }

    [Fact]
    public async Task Another_companys_trail_is_out_of_sight()
    {
        using (_db.AsSystem())
        {
            _db.AuditEntries.Add(new AuditEntry
            {
                TenantId = 2, At = Start, EntityType = nameof(Product), EntityId = "99", Action = AuditAction.Created,
            });
            await _db.SaveChangesAsync();
        }

        var page = await _sut.ListAsync(new AuditListQuery { Search = "99" });
        Assert.Equal(0, page.Total);
    }
}
