using HvacErp.Application.Common;
using HvacErp.Application.Dtos;
using HvacErp.Application.Services;
using HvacErp.Application.Tests.Support;
using HvacErp.Domain.Entities;
using HvacErp.Domain.Enums;
using HvacErp.Infrastructure.Persistence;

namespace HvacErp.Application.Tests.Services;

public class StructuralLookupServiceTests
{
    private readonly AppDbContext _db = TestDb.Create();
    private readonly StructuralLookupService _sut;

    public StructuralLookupServiceTests()
    {
        _db.RepairStatuses.AddRange(
            new RepairStatus { Code = RepairStatusCodes.New, Label = "New", SortOrder = 0 },
            new RepairStatus { Code = RepairStatusCodes.Urgent, Label = "Urgent", SortOrder = 1, Color = "#C62828" },
            new RepairStatus { Code = RepairStatusCodes.Closed, Label = "Closed", SortOrder = 7, Active = false });
        _db.QuoteStatuses.Add(new QuoteStatus { Code = QuoteStatusCodes.Recalled, Label = "Recalled" });
        _db.SaveChanges();
        _sut = new StructuralLookupService(_db);
    }

    private static UpdateStructuralLookupRequest Edit(string label = "Label", bool active = true, string? color = null, int order = 0, string? description = null) =>
        new(label, description, color, order, active);

    [Fact]
    public async Task Lists_every_row_in_order_with_retired_ones_and_what_the_app_requires()
    {
        var rows = await _sut.ListAsync("repair-statuses");

        Assert.Equal([RepairStatusCodes.New, RepairStatusCodes.Urgent, RepairStatusCodes.Closed], rows.Select(r => r.Code));
        Assert.Equal([true, false, false], rows.Select(r => r.Required));
        Assert.False(rows[2].Active);
    }

    [Fact]
    public async Task Edits_label_description_colour_order_and_active_but_never_the_code()
    {
        var saved = await _sut.UpdateAsync("repair-statuses", RepairStatusCodes.Urgent, Edit("  Very urgent ", false, "#ff0000", 5, "  Call back today "));

        Assert.Equal(new StructuralLookupDto(RepairStatusCodes.Urgent, "Very urgent", "Call back today", "#FF0000", 5, false, false), saved);
        var stored = _db.RepairStatuses.Single(s => s.Code == RepairStatusCodes.Urgent);
        Assert.Equal(("Very urgent", false, 5), (stored.Label, stored.Active, stored.SortOrder));

        var cleared = await _sut.UpdateAsync("repair-statuses", RepairStatusCodes.Urgent, Edit("Urgent", color: " "));
        Assert.Null(cleared.Color);
        Assert.Null(cleared.Description);
    }

    [Theory]
    [InlineData("repair-statuses", RepairStatusCodes.New)]
    [InlineData("quote-statuses", QuoteStatusCodes.Recalled)]
    public async Task A_code_the_application_relies_on_cannot_be_retired_but_can_be_relabelled(string kind, string code)
    {
        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.UpdateAsync(kind, code, Edit(active: false)));

        var renamed = await _sut.UpdateAsync(kind, code, Edit("Renamed"));
        Assert.Equal(("Renamed", true), (renamed.Label, renamed.Active));
    }

    [Theory]
    [InlineData("", null)]
    [InlineData("Label", "red")]
    [InlineData("Label", "#12345")]
    public async Task Refuses_a_missing_label_or_a_colour_that_is_not_hex(string label, string? color)
    {
        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.UpdateAsync("repair-statuses", RepairStatusCodes.Urgent, Edit(label, color: color)));

        Assert.Equal("Urgent", _db.RepairStatuses.Single(s => s.Code == RepairStatusCodes.Urgent).Label);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(StructuralLookupService.MaxSortOrder + 1)]
    public async Task Refuses_an_order_out_of_range(int order)
    {
        await Assert.ThrowsAsync<BusinessRuleException>(() => _sut.UpdateAsync("repair-statuses", RepairStatusCodes.Urgent, Edit("Urgent", order: order)));
    }

    [Fact]
    public async Task An_unknown_kind_or_code_is_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.ListAsync("colours"));
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.UpdateAsync("repair-statuses", "Nope", Edit()));
    }

    [Fact]
    public void Every_required_code_is_one_the_domain_declares()
    {
        var declared = typeof(RepairStatusCodes).Assembly.GetTypes()
            .Where(t => t.Namespace == "HvacErp.Domain.Enums" && t.Name.EndsWith("Codes"))
            .SelectMany(t => t.GetFields().Select(f => (string)f.GetRawConstantValue()!))
            .ToHashSet();

        Assert.All(StructuralLookupService.RequiredCodes.Values.SelectMany(c => c), code => Assert.Contains(code, declared));
    }
}
