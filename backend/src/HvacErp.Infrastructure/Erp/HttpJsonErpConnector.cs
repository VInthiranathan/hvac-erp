using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using HvacErp.Application.Erp;
using HvacErp.Domain.Entities;

namespace HvacErp.Infrastructure.Erp;

/// <summary>
/// Generic ERP connector: POSTs the <see cref="ErpOrder"/> document as JSON to
/// <c>{Erp:BaseUrl}/orders</c> with an API-key header and reads <c>{ "orderNumber": "…" }</c> back.
/// Fits ERPs (or an integration middleware) that accept a JSON order webhook, and the mock ERP.
/// 2xx (and 409 with an order number, an already-received order) is success; 408, 429, 5xx and
/// network errors are temporary; other 4xx are rejections.
/// The status of an accepted order is read with <c>GET {Erp:BaseUrl}/orders/{orderNumber}</c>,
/// answering <c>{ "status": "Open|InProgress|Fulfilled|Invoiced|Cancelled", "statusLabel": "…",
/// "invoiceNumber": "…" }</c> (label and invoice number optional).
/// </summary>
public sealed class HttpJsonErpConnector(HttpClient http, IOptionsMonitor<ErpOptions> options) : IErpConnector
{
    /// <summary>Provider name.</summary>
    public const string ProviderName = "Http";

    /// <inheritdoc />
    public string Name => ProviderName;

    /// <inheritdoc />
    public async Task<ErpPushResult> PushOrderAsync(ErpOrder order, CancellationToken cancellationToken = default)
    {
        var settings = options.CurrentValue;
        if (string.IsNullOrWhiteSpace(settings.BaseUrl))
        {
            return ErpPushResult.Rejected("Erp:BaseUrl is not configured.");
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{settings.BaseUrl.TrimEnd('/')}/orders")
        {
            Content = JsonContent.Create(order, options: ErpOrder.JsonOptions),
        };
        var (response, unreachable) = await SendAsync(request, settings, cancellationToken);
        if (response is null)
        {
            return ErpPushResult.TryLater(unreachable!);
        }

        using (response)
        {
            var orderNumber = await ReadOrderNumberAsync(response, cancellationToken);
            if (response.IsSuccessStatusCode || (response.StatusCode == HttpStatusCode.Conflict && orderNumber is not null))
            {
                return orderNumber is null
                    ? ErpPushResult.Rejected("The ERP accepted the order but returned no order number.")
                    : ErpPushResult.Accepted(orderNumber);
            }

            var error = $"ERP answered {(int)response.StatusCode} {response.ReasonPhrase}";
            return response.StatusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests || (int)response.StatusCode >= 500
                ? ErpPushResult.TryLater(error)
                : ErpPushResult.Rejected(error);
        }
    }

    /// <inheritdoc />
    public async Task<ErpStatusResult> GetOrderStatusAsync(string erpOrderNumber, CancellationToken cancellationToken = default)
    {
        var settings = options.CurrentValue;
        if (string.IsNullOrWhiteSpace(settings.BaseUrl))
        {
            return ErpStatusResult.Unavailable("Erp:BaseUrl is not configured.");
        }

        using var request = new HttpRequestMessage(
            HttpMethod.Get, $"{settings.BaseUrl.TrimEnd('/')}/orders/{Uri.EscapeDataString(erpOrderNumber)}");
        var (response, unreachable) = await SendAsync(request, settings, cancellationToken);
        if (response is null)
        {
            return ErpStatusResult.Unavailable(unreachable!);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                return ErpStatusResult.Unavailable($"ERP answered {(int)response.StatusCode} {response.ReasonPhrase}");
            }

            try
            {
                using var doc = await JsonDocument.ParseAsync(
                    await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
                var root = doc.RootElement;
                var raw = root.ValueKind == JsonValueKind.Object ? Text(root, "status") : null;
                if (ParseState(raw) is not { } state)
                {
                    return ErpStatusResult.Unavailable(raw is null
                        ? "The ERP's answer has no order status."
                        : $"The ERP answered an unknown order status '{Truncate(raw, 40)}'.");
                }

                return ErpStatusResult.Found(new ErpOrderStatus(state, Text(root, "statusLabel"), Text(root, "invoiceNumber")));
            }
            catch (JsonException)
            {
                return ErpStatusResult.Unavailable("The ERP's answer is not JSON.");
            }
        }
    }

    /// <summary>
    /// One of <see cref="ErpOrderStates"/> for the ERP's value, ignoring case and separators
    /// (<c>in_progress</c>, <c>In progress</c> …); null when it is none of them.
    /// </summary>
    public static string? ParseState(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var key = new string(value.Where(char.IsLetter).ToArray());
        return ErpOrderStates.All.FirstOrDefault(s => string.Equals(s, key, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Sends with the API key and the configured timeout; a null response comes with why the ERP
    /// could not be reached.
    /// </summary>
    private async Task<(HttpResponseMessage? Response, string? Unreachable)> SendAsync(
        HttpRequestMessage request, ErpOptions settings, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrEmpty(settings.ApiKey))
        {
            request.Headers.Add(settings.ApiKeyHeader, settings.ApiKey);
        }

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(settings.TimeoutSeconds));
            return (await http.SendAsync(request, timeout.Token), null);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            return (null, $"ERP not reachable: {ex.Message}");
        }
    }

    private static string? Text(JsonElement root, string property) =>
        root.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString()!.Trim()
            : null;

    private static string? Truncate(string? value, int length) =>
        value is null || value.Length <= length ? value : value[..length];

    private static async Task<string?> ReadOrderNumberAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            return doc.RootElement.ValueKind == JsonValueKind.Object
                   && doc.RootElement.TryGetProperty("orderNumber", out var number)
                   && number.ValueKind == JsonValueKind.String
                ? number.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
