using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using HvacErp.Application.Erp;
using HvacErp.Domain.Entities;
using HvacErp.Infrastructure.Persistence;

namespace HvacErp.Infrastructure.Erp;

/// <summary>An order received by the mock ERP (its own storage, not part of the business model).</summary>
public class MockErpOrder
{
    public int Id { get; set; }

    /// <summary>Number assigned by the mock, <c>ERP-yyyy-nnnnnn</c>.</summary>
    public string OrderNumber { get; set; } = string.Empty;

    /// <summary>The sender's reference (<see cref="ErpOrder.ExternalReference"/>); unique, for idempotency.</summary>
    public string ExternalReference { get; set; } = string.Empty;

    public string CustomerName { get; set; } = string.Empty;
    public decimal FinalPrice { get; set; }
    public int LineCount { get; set; }
    public DateTime ReceivedAt { get; set; } = DateTime.UtcNow;

    /// <summary>The document as received.</summary>
    public string PayloadJson { get; set; } = "{}";

    /// <summary>Where the order stands, one of <see cref="ErpOrderStates"/>; a new order is open.</summary>
    public string Status { get; set; } = ErpOrderStates.Open;

    /// <summary>Number of the invoice, <c>FT-yyyy-nnnnnn</c>, assigned when the order is invoiced.</summary>
    public string? InvoiceNumber { get; set; }

    /// <summary>When <see cref="Status"/> last changed; null while the order is as received.</summary>
    public DateTime? StatusChangedAt { get; set; }
}

/// <summary>Outcome of a push to the mock ERP.</summary>
public sealed record MockErpReceipt(string OrderNumber, bool Duplicate);

/// <summary>
/// The mock ERP: stores pushed orders like a real ERP would, assigns order numbers, deduplicates by
/// external reference and can fail on purpose (<see cref="MockErpOptions.FailureRate"/>). Orders move
/// through open → in progress → fulfilled → invoiced (or cancelled) from the page, or on their own
/// with <see cref="MockErpOptions.AdvanceMinutes"/>.
/// </summary>
public sealed class MockErpService(AppDbContext db, IOptionsMonitor<MockErpOptions> options, TimeProvider clock, IHostEnvironment environment)
{
    /// <summary>
    /// Whether the mock is enabled and has an API key — and, in Production, is explicitly allowed
    /// there (<see cref="MockErpOptions.AllowInProduction"/>).
    /// </summary>
    public bool Enabled => options.CurrentValue is { Enabled: true, ApiKey.Length: > 0 } o
        && (!environment.IsProduction() || o.AllowInProduction);

    /// <summary>Constant-time check of a caller's key.</summary>
    public bool IsAuthorized(string? key)
    {
        var expected = options.CurrentValue.ApiKey;
        return !string.IsNullOrEmpty(key) && !string.IsNullOrEmpty(expected)
            && System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.UTF8.GetBytes(key), System.Text.Encoding.UTF8.GetBytes(expected));
    }

    /// <summary>True when this push should be failed on purpose.</summary>
    public bool ShouldFail() => Random.Shared.NextDouble() < options.CurrentValue.FailureRate;

    /// <summary>Stores an order (or returns the existing one for a repeated external reference).</summary>
    public async Task<MockErpReceipt> ReceiveAsync(ErpOrder order, string payloadJson, CancellationToken cancellationToken)
    {
        var existing = await db.MockErpOrders.AsNoTracking()
            .FirstOrDefaultAsync(o => o.ExternalReference == order.ExternalReference, cancellationToken);
        if (existing is not null)
        {
            return new MockErpReceipt(existing.OrderNumber, Duplicate: true);
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var row = new MockErpOrder
        {
            ExternalReference = order.ExternalReference,
            CustomerName = order.Customer.Name,
            FinalPrice = order.Totals.FinalPrice,
            LineCount = order.Lines.Count,
            ReceivedAt = now,
            PayloadJson = payloadJson,
        };
        db.MockErpOrders.Add(row);
        await db.SaveChangesAsync(cancellationToken);

        row.OrderNumber = $"ERP-{now:yyyy}-{row.Id:000000}";
        await db.SaveChangesAsync(cancellationToken);
        return new MockErpReceipt(row.OrderNumber, Duplicate: false);
    }

    /// <summary>
    /// An order by its number, or null. With <see cref="MockErpOptions.AdvanceMinutes"/> set it first
    /// moves one state on when that long has passed since its last change.
    /// </summary>
    public async Task<MockErpOrder?> GetAsync(string orderNumber, CancellationToken cancellationToken)
    {
        var order = await db.MockErpOrders.FirstOrDefaultAsync(o => o.OrderNumber == orderNumber, cancellationToken);
        var minutes = options.CurrentValue.AdvanceMinutes;
        var now = clock.GetUtcNow().UtcDateTime;
        if (order is not null && minutes > 0 && !ErpOrderStates.IsFinal(order.Status)
            && (order.StatusChangedAt ?? order.ReceivedAt).AddMinutes(minutes) <= now)
        {
            Advance(order, now);
            await db.SaveChangesAsync(cancellationToken);
        }

        return order;
    }

    /// <summary>
    /// Moves an order one state on, or cancels it; an invoiced or cancelled order stays as it is.
    /// Returns the order, or null when there is none with that number.
    /// </summary>
    public async Task<MockErpOrder?> ChangeAsync(string orderNumber, bool cancel, CancellationToken cancellationToken)
    {
        var order = await db.MockErpOrders.FirstOrDefaultAsync(o => o.OrderNumber == orderNumber, cancellationToken);
        if (order is null || ErpOrderStates.IsFinal(order.Status))
        {
            return order;
        }

        var now = clock.GetUtcNow().UtcDateTime;
        if (cancel)
        {
            order.Status = ErpOrderStates.Cancelled;
            order.StatusChangedAt = now;
        }
        else
        {
            Advance(order, now);
        }

        await db.SaveChangesAsync(cancellationToken);
        return order;
    }

    /// <summary>The mock's own wording for a state, as an ERP would show its status codes.</summary>
    public static string Label(string status) => status switch
    {
        ErpOrderStates.Open => "10 Registered",
        ErpOrderStates.InProgress => "20 In production",
        ErpOrderStates.Fulfilled => "30 Delivered",
        ErpOrderStates.Invoiced => "40 Invoiced",
        ErpOrderStates.Cancelled => "90 Cancelled",
        _ => status,
    };

    private static void Advance(MockErpOrder order, DateTime now)
    {
        order.Status = order.Status switch
        {
            ErpOrderStates.Open => ErpOrderStates.InProgress,
            ErpOrderStates.InProgress => ErpOrderStates.Fulfilled,
            _ => ErpOrderStates.Invoiced,
        };
        if (order.Status == ErpOrderStates.Invoiced)
        {
            order.InvoiceNumber = $"FT-{now:yyyy}-{order.Id:000000}";
        }
        order.StatusChangedAt = now;
    }

    /// <summary>The most recent orders received.</summary>
    public Task<List<MockErpOrder>> ListAsync(int take, CancellationToken cancellationToken) =>
        db.MockErpOrders.AsNoTracking().OrderByDescending(o => o.ReceivedAt).Take(take).ToListAsync(cancellationToken);

    /// <summary>Indented JSON for display.</summary>
    public static string Pretty(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            return JsonSerializer.Serialize(doc.RootElement, new JsonSerializerOptions { WriteIndented = true });
        }
        catch (JsonException)
        {
            return json;
        }
    }
}
