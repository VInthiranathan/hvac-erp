namespace HvacErp.Application.Dtos;

/// <summary>A product type for its Admin, with how many service items it classifies.</summary>
public record ProductTypeAdminDto(int Id, string Name, string? Description, int ServiceItems);

/// <summary>Adds or edits a product type.</summary>
/// <param name="Name">Unique in the company.</param>
/// <param name="Description">Optional.</param>
public record UpsertProductTypeRequest(string Name, string? Description);

/// <summary>Adds or edits a service item (labour or consumable line).</summary>
/// <param name="Name">Shown on quotes, repairs and PDFs; unique in the company.</param>
/// <param name="Description">Optional.</param>
/// <param name="Price">Unit price, not negative. A new price applies to lines added from now on.</param>
/// <param name="ProductTypeId">Optional classification.</param>
/// <param name="Active">
/// False retires it: it stays on the records that name it and is no longer offered. A row the pricing
/// engine reads (with a code) stays active.
/// </param>
public record UpsertServiceItemRequest(string Name, string? Description, decimal Price, int? ProductTypeId, bool Active = true);

/// <summary>Adds or edits an extra-work type.</summary>
/// <param name="Code">Stable key, unique in the company: letters, digits and underscores, set when the type is added and fixed after.</param>
/// <param name="Label">Shown on the quote form and the PDF.</param>
/// <param name="Description">Optional.</param>
/// <param name="DefaultPrice">Unit price, not negative.</param>
/// <param name="QuantityBased">True when the line takes a quantity (metres, holes); false for an on/off extra.</param>
/// <param name="ExcludedFromVat">True for an extra billed flat, outside the VAT-blended total.</param>
/// <param name="SortOrder">Position on the quote form.</param>
/// <param name="Active">False retires it: it stays on the quotes that name it and is no longer offered.</param>
public record UpsertExtraTypeRequest(
    string Code,
    string Label,
    string? Description,
    decimal DefaultPrice,
    bool QuantityBased,
    bool ExcludedFromVat,
    int SortOrder,
    bool Active = true);

/// <summary>
/// A price list for its Admin: its percentages and fees, the cascading discount ladder in order,
/// and how many products use it.
/// </summary>
public record PriceListAdminDto(
    int Id,
    string Description,
    decimal Vat,
    decimal Markup,
    decimal InitialDiscount,
    decimal TransportFee,
    decimal WasteDisposalFee,
    decimal DepositFee,
    bool CoversExternalCode,
    IReadOnlyList<decimal> DiscountTiers,
    int Products);

/// <summary>Adds or edits a price list.</summary>
/// <param name="Description">Unique in the company.</param>
/// <param name="Vat">Percentage, 0–100.</param>
/// <param name="Markup">Percentage, not negative.</param>
/// <param name="InitialDiscount">Percentage, 0–100.</param>
/// <param name="TransportFee">Amount, not negative.</param>
/// <param name="WasteDisposalFee">Amount, not negative.</param>
/// <param name="DepositFee">Amount, not negative.</param>
/// <param name="CoversExternalCode">Whether the list covers units with an external (supplier) code.</param>
/// <param name="DiscountTiers">
/// The cascading discount ladder, applied in this order, each a percentage from 0 to 100; at most
/// <c>CatalogueService.MaxDiscountTiers</c>. It replaces the list's ladder; it applies to quotes
/// priced from now on.
/// </param>
public record UpsertPriceListRequest(
    string Description,
    decimal Vat,
    decimal Markup,
    decimal InitialDiscount,
    decimal TransportFee,
    decimal WasteDisposalFee,
    decimal DepositFee,
    bool CoversExternalCode,
    IReadOnlyList<decimal>? DiscountTiers);
