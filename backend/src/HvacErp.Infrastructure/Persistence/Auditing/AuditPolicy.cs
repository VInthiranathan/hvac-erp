using System.Collections.Frozen;
using HvacErp.Domain.Entities;

namespace HvacErp.Infrastructure.Persistence.Auditing;

/// <summary>How one audited entity is written down.</summary>
/// <param name="Type">The entity.</param>
/// <param name="NotRecorded">
/// Properties whose change is recorded without the values: a customer's identity and contact details,
/// free text about their home, secrets and whole documents. The audit trail must not become a second
/// copy of personal data, so erasing a client never has to touch it.
/// </param>
/// <param name="Ignored">Properties not recorded at all (storage paths and creation stamps).</param>
public sealed record AuditedEntity(Type Type, FrozenSet<string> NotRecorded, FrozenSet<string> Ignored);

/// <summary>
/// The rows the audit trail follows: who may do what, a company's settings, its catalogue and prices,
/// and its customers and their records. Line tables (a quote's units, extras, service items) are not
/// audited on their own: the totals on their parent are. Every property is recorded except the key,
/// the tenant, concurrency tokens, shadow properties, <c>CreatedAt</c> / <c>UpdatedAt</c> /
/// <c>UpdatedBy</c> stamps and what each entity lists below.
/// </summary>
public static class AuditPolicy
{
    private static readonly string[] Stamps = ["CreatedAt", "UpdatedAt", "UpdatedBy"];

    private static readonly FrozenDictionary<Type, AuditedEntity> Entities = new[]
    {
        // Who may do what.
        Audit<TenantMembership>(),
        Audit<StoreAccess>(),
        Audit<Store>(),
        Audit<Installer>(notRecorded: [nameof(Installer.Mobile), nameof(Installer.Email)]),
        Audit<Operator>(notRecorded: [nameof(Operator.Email)]),

        // The company's settings.
        Audit<TenantBranding>(),
        Audit<TenantErpConnection>(notRecorded: [nameof(TenantErpConnection.ApiKeyProtected)]),
        Audit<PdfTemplate>(notRecorded: [nameof(PdfTemplate.DefinitionJson)]),

        // Catalogue and prices.
        Audit<ProductPriceList>(),
        Audit<PriceListDiscountTier>(),
        Audit<Product>(),
        Audit<ProductType>(),
        Audit<ServiceItem>(),
        Audit<ExtraType>(),
        Audit<IncentiveScheme>(),
        Audit<ClientSource>(),

        // Customers and their records.
        Audit<Client>(notRecorded:
        [
            nameof(Client.FullName), nameof(Client.Address), nameof(Client.City), nameof(Client.Phone),
            nameof(Client.Mobile), nameof(Client.Email), nameof(Client.TaxCode), nameof(Client.ShippingAddress),
            nameof(Client.ShippingCity),
        ]),
        Audit<Quote>(
            notRecorded:
            [
                nameof(Quote.InstallationAddress), nameof(Quote.InstallationCity), nameof(Quote.InstallationPositionNotes),
                nameof(Quote.FloorPlanSketchJson), nameof(Quote.FloorPlanImageUrl),
            ],
            ignored: [nameof(Quote.PdfPath)]),
        Audit<Repair>(
            notRecorded: [nameof(Repair.Description), nameof(Repair.FloorPlanSketchJson)],
            ignored: [nameof(Repair.PdfPath), nameof(Repair.InsertedAt)]),
        Audit<ScheduledInstallation>(
            notRecorded: [nameof(ScheduledInstallation.Notes), nameof(ScheduledInstallation.FloorPlanSketchJson)],
            ignored: [nameof(ScheduledInstallation.ReportPdfPath)]),
        Audit<FGasRecord>(),
    }.ToFrozenDictionary(e => e.Type);

    /// <summary>Every audited entity.</summary>
    public static IEnumerable<AuditedEntity> All => Entities.Values;

    /// <summary>How <paramref name="type"/> is audited, or null when it is not.</summary>
    public static AuditedEntity? For(Type type) => Entities.GetValueOrDefault(type);

    private static AuditedEntity Audit<T>(string[]? notRecorded = null, string[]? ignored = null) where T : ITenantOwned =>
        new(typeof(T), (notRecorded ?? []).ToFrozenSet(), Stamps.Concat(ignored ?? []).ToFrozenSet());
}
