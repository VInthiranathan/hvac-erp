using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using HvacErp.Application.Erp;
using HvacErp.Domain.Entities;
using HvacErp.Infrastructure.Erp;

namespace HvacErp.Api.Controllers;

/// <summary>
/// A mock of the main ERP's order API (<c>/mock-erp</c>), for development and demos: the
/// <c>Http</c> ERP connector can point at it. Off unless <c>MockErp:Enabled</c>; machine-to-machine,
/// so it takes an API key instead of a user session.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("mock-erp")]
[ApiExplorerSettings(IgnoreApi = true)]
public class MockErpController(MockErpService mock) : ControllerBase
{
    private const string KeyHeader = "X-Api-Key";

    /// <summary>The connection check of the <c>Http</c> contract: 200 when the key is right.</summary>
    [HttpGet("api/ping")]
    [AllowAnonymous]
    public IActionResult Ping() =>
        Denied(Request.Headers[KeyHeader]) ?? Ok(new { erp = "mock", ok = true });

    /// <summary>
    /// Receives an order: 201 with <c>{ orderNumber }</c>, 200 with the same number for an order
    /// already received (by external reference), 503 when failing on purpose.
    /// </summary>
    [HttpPost("api/orders")]
    [AllowAnonymous]
    public async Task<IActionResult> ReceiveOrder([FromBody] JsonElement body, CancellationToken cancellationToken)
    {
        if (Denied(Request.Headers[KeyHeader]) is { } denied)
        {
            return denied;
        }
        if (mock.ShouldFail())
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = "Mock ERP: simulated outage" });
        }

        ErpOrder order;
        try
        {
            order = ErpOrder.FromJson(body.GetRawText());
        }
        catch (JsonException ex)
        {
            return BadRequest(new { error = $"Not an ERP order document: {ex.Message}" });
        }
        if (string.IsNullOrWhiteSpace(order.ExternalReference) || order.Customer is null || order.Lines is null)
        {
            return BadRequest(new { error = "externalReference, customer and lines are required." });
        }

        var receipt = await mock.ReceiveAsync(order, body.GetRawText(), cancellationToken);
        return receipt.Duplicate
            ? Ok(new { orderNumber = receipt.OrderNumber, duplicate = true })
            : StatusCode(StatusCodes.Status201Created, new { orderNumber = receipt.OrderNumber, duplicate = false });
    }

    /// <summary>
    /// Where an order stands: <c>{ orderNumber, externalReference, status, statusLabel,
    /// invoiceNumber, statusChangedAt }</c>, 404 for an unknown number. The <c>Http</c> connector reads it.
    /// </summary>
    [HttpGet("api/orders/{orderNumber}")]
    public async Task<IActionResult> GetOrder(string orderNumber, CancellationToken cancellationToken)
    {
        if (Denied(Request.Headers[KeyHeader]) is { } denied)
        {
            return denied;
        }

        return await mock.GetAsync(orderNumber, cancellationToken) is { } order ? Ok(Status(order)) : NotFound();
    }

    /// <summary>Moves an order one state on (open → in progress → fulfilled → invoiced); 404 for an unknown number.</summary>
    [HttpPost("api/orders/{orderNumber}/advance")]
    [AllowAnonymous]
    public Task<IActionResult> Advance(string orderNumber, CancellationToken cancellationToken) =>
        ChangeAsync(orderNumber, cancel: false, cancellationToken);

    /// <summary>Cancels an order that is not invoiced yet; 404 for an unknown number.</summary>
    [HttpPost("api/orders/{orderNumber}/cancel")]
    [AllowAnonymous]
    public Task<IActionResult> Cancel(string orderNumber, CancellationToken cancellationToken) =>
        ChangeAsync(orderNumber, cancel: true, cancellationToken);

    /// <summary>The page's buttons: change an order, then back to the page (<c>?key=…</c>).</summary>
    [HttpPost("orders/{orderNumber}/{change:regex(^(advance|cancel)$)}")]
    [AllowAnonymous]
    public async Task<IActionResult> ChangeFromPage(
        string orderNumber, string change, [FromQuery] string? key, CancellationToken cancellationToken)
    {
        if (Denied(key) is { } denied)
        {
            return denied;
        }

        await mock.ChangeAsync(orderNumber, cancel: change == "cancel", cancellationToken);
        Response.Headers.Location = PageUrl(key!);
        return StatusCode(StatusCodes.Status303SeeOther);
    }

    private async Task<IActionResult> ChangeAsync(string orderNumber, bool cancel, CancellationToken cancellationToken)
    {
        if (Denied(Request.Headers[KeyHeader]) is { } denied)
        {
            return denied;
        }

        return await mock.ChangeAsync(orderNumber, cancel, cancellationToken) is { } order ? Ok(Status(order)) : NotFound();
    }

    private static object Status(MockErpOrder order) => new
    {
        order.OrderNumber,
        order.ExternalReference,
        status = order.Status,
        statusLabel = MockErpService.Label(order.Status),
        order.InvoiceNumber,
        order.StatusChangedAt,
    };

    /// <summary>The latest orders received, as JSON.</summary>
    [HttpGet("api/orders")]
    public async Task<IActionResult> ListOrders(CancellationToken cancellationToken)
    {
        if (Denied(Request.Headers[KeyHeader]) is { } denied)
        {
            return denied;
        }

        var orders = await mock.ListAsync(100, cancellationToken);
        return Ok(orders.Select(o => new
        {
            o.OrderNumber, o.ExternalReference, o.CustomerName, o.FinalPrice, o.LineCount, o.ReceivedAt, o.Status, o.InvoiceNumber,
        }));
    }

    /// <summary>A page listing the received orders (<c>/mock-erp?key=…</c>).</summary>
    [HttpGet]
    public async Task<IActionResult> Page([FromQuery] string? key, CancellationToken cancellationToken)
    {
        if (Denied(key) is { } denied)
        {
            return denied;
        }

        var orders = await mock.ListAsync(100, cancellationToken);
        var rows = new StringBuilder();
        foreach (var o in orders)
        {
            var buttons = ErpOrderStates.IsFinal(o.Status)
                ? string.Empty
                : $"""
                  <form method="post" action="{Html(ChangeUrl(o.OrderNumber, "advance", key!))}"><button>Advance</button></form>
                  <form method="post" action="{Html(ChangeUrl(o.OrderNumber, "cancel", key!))}"><button>Cancel</button></form>
                  """;
            var invoice = o.InvoiceNumber is null ? string.Empty : $"<br>Invoice <b>{Html(o.InvoiceNumber)}</b>";
            rows.Append($"""
                <tr>
                  <td><b>{Html(o.OrderNumber)}</b></td>
                  <td>{o.ReceivedAt:yyyy-MM-dd HH:mm} UTC</td>
                  <td>{Html(o.ExternalReference)}</td>
                  <td>{Html(o.CustomerName)}</td>
                  <td class="num">{o.FinalPrice:N2} €</td>
                  <td class="num">{o.LineCount}</td>
                  <td>{Html(MockErpService.Label(o.Status))}{invoice}<div class="actions">{buttons}</div></td>
                </tr>
                <tr><td colspan="7"><details><summary>Order document</summary><pre>{Html(MockErpService.Pretty(o.PayloadJson))}</pre></details></td></tr>
                """);
        }

        var html = $$"""
            <!doctype html>
            <html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
            <title>Mock ERP</title>
            <style>
              body { font: 14px system-ui, sans-serif; margin: 24px; color: #1d1d1f; background: #fafafa; }
              h1 { font-size: 20px; margin: 0 0 4px; } p { color: #555; margin: 0 0 16px; }
              table { border-collapse: collapse; width: 100%; background: #fff; }
              th, td { text-align: left; padding: 8px 10px; border-bottom: 1px solid #e5e5e5; vertical-align: top; }
              th { background: #f0f0f0; } .num { text-align: right; white-space: nowrap; }
              pre { margin: 8px 0 0; font-size: 12px; overflow: auto; max-height: 360px; background: #f6f8fa; padding: 8px; }
              .actions { display: flex; gap: 6px; margin-top: 6px; } .actions form { margin: 0; }
              @media (prefers-color-scheme: dark) { body { background: #111; color: #eee; } table { background: #1b1b1b; }
                th { background: #262626; } th, td { border-color: #333; } p { color: #aaa; } pre { background: #222; } }
            </style></head>
            <body>
              <h1>Mock ERP: received orders</h1>
              <p>{{orders.Count}} most recent orders pushed by HVAC ERP. Development mock of the main ERP's order API:
                <i>Advance</i> moves an order one state on (the last one invoices it), and HVAC ERP reads the status back.</p>
              <table>
                <thead><tr><th>ERP order</th><th>Received</th><th>Reference</th><th>Customer</th><th class="num">Total</th><th class="num">Lines</th><th>Status</th></tr></thead>
                <tbody>{{(rows.Length == 0 ? "<tr><td colspan=\"7\">No orders yet.</td></tr>" : rows.ToString())}}</tbody>
              </table>
            </body></html>
            """;
        return Content(html, "text/html; charset=utf-8");
    }

    /// <summary>404 while the mock is off (as if it did not exist), 401 for a wrong or missing key.</summary>
    private IActionResult? Denied(string? key) =>
        !mock.Enabled ? NotFound()
        : !mock.IsAuthorized(key) ? Unauthorized()
        : null;

    private string PageUrl(string key) => $"{Request.PathBase}/mock-erp?key={Uri.EscapeDataString(key)}";

    private string ChangeUrl(string orderNumber, string change, string key) =>
        $"{Request.PathBase}/mock-erp/orders/{Uri.EscapeDataString(orderNumber)}/{change}?key={Uri.EscapeDataString(key)}";

    private static string Html(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);
}
