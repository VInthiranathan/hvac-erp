using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using HvacErp.Application.Common;
using HvacErp.Application.Dtos;
using HvacErp.Application.Interfaces;
using HvacErp.Domain.Entities;
using HvacErp.Domain.Enums;

namespace HvacErp.Application.Services;

/// <summary>Default <see cref="IStructuralLookupService"/> over EF Core. The tables are shared, so no tenant filter applies.</summary>
public partial class StructuralLookupService(IAppDbContext context) : IStructuralLookupService
{
    /// <summary>
    /// The codes the application relies on, per kind: every quote status (the workflow moves between them),
    /// both duct system types (the pricing engine prices each), and the defaults new records take.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, IReadOnlySet<string>> RequiredCodes = new Dictionary<string, IReadOnlySet<string>>
    {
        ["repair-statuses"] = new HashSet<string> { RepairStatusCodes.New },
        ["quote-statuses"] = new HashSet<string>
        {
            QuoteStatusCodes.Draft, QuoteStatusCodes.SurveyDone, QuoteStatusCodes.Recalled, QuoteStatusCodes.Confirmed,
        },
        ["vat-options"] = new HashSet<string> { VatCodes.Standard22 },
        ["day-slots"] = new HashSet<string> { DaySlotCodes.Morning },
        ["quote-departments"] = new HashSet<string> { QuoteDepartmentCodes.Store },
        ["duct-system-types"] = new HashSet<string> { DuctSystemTypeCodes.Standard, DuctSystemTypeCodes.Airzone },
    };

    /// <summary>The highest position a row can take in its list (the SPA's form uses the same bound).</summary>
    public const int MaxSortOrder = 9999;

    public IReadOnlyList<string> Kinds { get; } = [.. RequiredCodes.Keys];

    private IQueryable<LookupBase> Rows(string kind) => kind switch
    {
        "repair-statuses" => context.RepairStatuses,
        "quote-statuses" => context.QuoteStatuses,
        "vat-options" => context.VatOptions,
        "day-slots" => context.DaySlots,
        "quote-departments" => context.QuoteDepartments,
        "duct-system-types" => context.DuctSystemTypes,
        _ => throw new NotFoundException("Lookup", kind),
    };

    public async Task<List<StructuralLookupDto>> ListAsync(string kind, CancellationToken cancellationToken = default)
    {
        var rows = await Rows(kind).AsNoTracking().OrderBy(r => r.SortOrder).ThenBy(r => r.Code).ToListAsync(cancellationToken);
        return rows.ConvertAll(r => ToDto(kind, r));
    }

    public async Task<StructuralLookupDto> UpdateAsync(
        string kind, string code, UpdateStructuralLookupRequest request, CancellationToken cancellationToken = default)
    {
        var row = await Rows(kind).FirstOrDefaultAsync(r => r.Code == code, cancellationToken)
            ?? throw new NotFoundException(kind, code);

        var color = AdminInput.Optional(request.Color, 7, "colour");
        if (color is not null && !HexColor().IsMatch(color))
        {
            throw new BusinessRuleException($"'{color}' is not a colour: use #RRGGBB.");
        }
        if (request.SortOrder is < 0 or > MaxSortOrder)
        {
            throw new BusinessRuleException($"The order must be between 0 and {MaxSortOrder}.");
        }
        if (!request.Active && IsRequired(kind, code))
        {
            throw new BusinessRuleException($"'{code}' is used by the application itself, so it cannot be retired.");
        }

        row.Label = AdminInput.Required(request.Label, 100, "A label is required.");
        row.Description = AdminInput.Optional(request.Description, 500, "description");
        row.Color = color?.ToUpperInvariant();
        row.SortOrder = request.SortOrder;
        row.Active = request.Active;
        await context.SaveChangesAsync(cancellationToken);
        return ToDto(kind, row);
    }

    private static bool IsRequired(string kind, string code) => RequiredCodes[kind].Contains(code);

    private static StructuralLookupDto ToDto(string kind, LookupBase r) =>
        new(r.Code, r.Label, r.Description, r.Color, r.SortOrder, r.Active, IsRequired(kind, r.Code));

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex HexColor();
}
