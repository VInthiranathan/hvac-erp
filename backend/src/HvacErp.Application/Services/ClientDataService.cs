using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using HvacErp.Application.Common;
using HvacErp.Application.Dtos;
using HvacErp.Application.Interfaces;
using HvacErp.Domain.Entities;
using HvacErp.Domain.Enums;

namespace HvacErp.Application.Services;

/// <summary>Default <see cref="IClientDataService"/>: reads through the record services, so each part looks as its own screen shows it.</summary>
public class ClientDataService(
    IAppDbContext context,
    IClientService clients,
    IQuoteService quotes,
    IRepairService repairs,
    IInstallationService installations,
    IFGasRecordService fgasRecords,
    ICurrentUser currentUser,
    TimeProvider time) : IClientDataService
{
    /// <inheritdoc />
    public async Task<ClientDataExportDto> ExportAsync(int clientId, CancellationToken cancellationToken = default)
    {
        currentUser.EnsureInRole("export a client's data", UserRole.Admin);
        var client = await clients.GetByIdAsync(clientId, cancellationToken);
        await EnsureEveryStoreAsync(cancellationToken);

        var referredBy = client.ReferredByClientId is { } referrerId
            ? await context.Clients.Where(c => c.Id == referrerId).Select(c => c.Code).FirstOrDefaultAsync(cancellationToken)
            : null;

        var quoteIds = await context.Quotes.Where(q => q.ClientId == clientId).OrderBy(q => q.Id).Select(q => q.Id).ToListAsync(cancellationToken);
        var repairIds = await context.Repairs.Where(r => r.ClientId == clientId).OrderBy(r => r.Id).Select(r => r.Id).ToListAsync(cancellationToken);
        var installationIds = await context.ScheduledInstallations
            .Where(i => i.Quote.ClientId == clientId).OrderBy(i => i.Id).Select(i => i.Id).ToListAsync(cancellationToken);
        var orders = await context.ErpOrderExports
            .Where(e => e.Quote.ClientId == clientId)
            .OrderBy(e => e.Id)
            .Select(e => new { e.QuoteId, e.Status, e.ErpOrderNumber, e.InvoiceNumber, e.CreatedAt, e.SentAt, e.PayloadJson })
            .ToListAsync(cancellationToken);

        var quoteDetails = new List<QuoteDetailDto>();
        var fgas = new List<FGasRecordDto>();
        foreach (var id in quoteIds)
        {
            quoteDetails.Add(await quotes.GetByIdAsync(id, cancellationToken));
            fgas.AddRange(await fgasRecords.GetForQuoteAsync(id, cancellationToken));
        }
        var repairDetails = new List<RepairDetailDto>();
        foreach (var id in repairIds)
        {
            repairDetails.Add(await repairs.GetByIdAsync(id, cancellationToken));
            fgas.AddRange(await fgasRecords.GetForRepairAsync(id, cancellationToken));
        }
        var installationDetails = new List<ScheduledInstallationDto>();
        foreach (var id in installationIds)
        {
            installationDetails.Add(await installations.GetByIdAsync(id, cancellationToken));
        }

        var exportedAt = time.GetUtcNow().UtcDateTime;
        // Recorded like a change, though nothing changed: who took a copy of this person's data, and when.
        context.AuditEntries.Add(new AuditEntry
        {
            At = exportedAt,
            UserId = Cut(currentUser.Id),
            UserName = Cut(currentUser.Name),
            Entity = nameof(Client),
            EntityKey = clientId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            Action = AuditActions.Exported,
        });
        await context.SaveChangesAsync(cancellationToken);

        return new ClientDataExportDto(
            exportedAt,
            currentUser.Name,
            client,
            referredBy,
            quoteDetails,
            [.. orders.Select(o => new ClientErpOrderDto(
                o.QuoteId, o.Status, o.ErpOrderNumber, o.InvoiceNumber, o.CreatedAt, o.SentAt, Parse(o.PayloadJson)))],
            repairDetails,
            installationDetails,
            fgas);
    }

    // Store-owned records are filtered to the caller's stores: an export from a narrower view would
    // silently miss records, so it is refused instead.
    private async Task EnsureEveryStoreAsync(CancellationToken cancellationToken)
    {
        var stores = await context.Stores.Select(s => s.Id).ToListAsync(cancellationToken);
        var missing = stores.Except(context.Tenant.StoreIds).Count();
        if (missing > 0)
        {
            throw new BusinessRuleException(
                $"A client's data export covers every store, and {missing} of the company's {stores.Count} stores are outside your current view. Work across all stores, with access to each, and try again.");
        }
    }

    private static string? Cut(string? text) =>
        text is null || text.Length <= AuditEntry.UserMaxLength ? text : text[..AuditEntry.UserMaxLength];

    private static JsonElement Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }
}
