using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Options;
using HvacErp.Application.Erp;

namespace HvacErp.Infrastructure.Erp;

/// <summary>
/// Keeps the ERP calls on the public internet. A company's Admin types the ERP address, so without
/// this the API could be pointed at the server's own network — the hosting platform's private
/// services, a cloud metadata endpoint, a database. Checked twice: when the address is saved
/// (<see cref="Check"/>), and on every connection (<see cref="ConnectAsync"/>), after DNS
/// resolution, so a name that later resolves to a private address is refused too. The HTTP client
/// follows no redirects and uses no proxy, so the connection checked is the one that carries the call.
/// <c>Erp:AllowInsecureHttp</c> and <c>Erp:AllowPrivateNetworks</c> relax it for development
/// (the mock ERP on <c>http://localhost</c>).
/// </summary>
public sealed class ErpNetworkGuard(IOptionsMonitor<ErpOptions> options) : IErpAddressPolicy
{
    /// <summary>Shown when an address is on a network the server does not call.</summary>
    public const string PrivateNetworkMessage =
        "The ERP address points to a private or local network, which the server does not call. Use the ERP's public address.";

    /// <inheritdoc />
    public string? Check(Uri baseUrl)
    {
        var settings = options.CurrentValue;
        if (baseUrl.Scheme != Uri.UriSchemeHttps && !(settings.AllowInsecureHttp && baseUrl.Scheme == Uri.UriSchemeHttp))
        {
            return "The ERP address must start with https://, so that the orders and the API key travel encrypted.";
        }

        if (settings.AllowPrivateNetworks)
        {
            return null;
        }

        var host = baseUrl.IdnHost.TrimEnd('.');
        if (IPAddress.TryParse(host.Trim('[', ']'), out var address))
        {
            return IsPublic(address) ? null : PrivateNetworkMessage;
        }

        return host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
               || !host.Contains('.')
               || host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)
               || host.EndsWith(".local", StringComparison.OrdinalIgnoreCase)
               || host.EndsWith(".internal", StringComparison.OrdinalIgnoreCase)
            ? PrivateNetworkMessage
            : null;
    }

    /// <summary>
    /// <see cref="SocketsHttpHandler.ConnectCallback"/>: resolves the host and connects to its first
    /// public address; refuses when it has none (unless private networks are allowed).
    /// </summary>
    public async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken cancellationToken)
    {
        var endpoint = context.DnsEndPoint;
        var addresses = IPAddress.TryParse(endpoint.Host.Trim('[', ']'), out var literal)
            ? [literal]
            : await Dns.GetHostAddressesAsync(endpoint.Host, cancellationToken);

        var allowPrivate = options.CurrentValue.AllowPrivateNetworks;
        var allowed = addresses.Where(a => allowPrivate || IsPublic(a)).ToList();
        if (allowed.Count == 0)
        {
            throw new HttpRequestException(PrivateNetworkMessage);
        }

        Exception? last = null;
        foreach (var address in allowed)
        {
            var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                await socket.ConnectAsync(new IPEndPoint(address, endpoint.Port), cancellationToken);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch (Exception ex) when (ex is SocketException)
            {
                socket.Dispose();
                last = ex;
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }

        throw new HttpRequestException($"Could not connect to {endpoint.Host}:{endpoint.Port}.", last);
    }

    /// <summary>
    /// False for loopback, private, carrier-grade NAT, link-local (cloud metadata), unique-local,
    /// multicast, documentation, benchmarking and reserved addresses, in IPv4 and IPv6.
    /// </summary>
    public static bool IsPublic(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = address.GetAddressBytes();
            return !(b[0] == 0
                     || b[0] == 10
                     || b[0] == 127
                     || (b[0] == 100 && b[1] >= 64 && b[1] <= 127)
                     || (b[0] == 169 && b[1] == 254)
                     || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
                     || (b[0] == 192 && b[1] == 0 && (b[2] == 0 || b[2] == 2))
                     || (b[0] == 192 && b[1] == 168)
                     || (b[0] == 198 && (b[1] == 18 || b[1] == 19))
                     || (b[0] == 198 && b[1] == 51 && b[2] == 100)
                     || (b[0] == 203 && b[1] == 0 && b[2] == 113)
                     || b[0] >= 224);
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (IPAddress.IsLoopback(address) || address.Equals(IPAddress.IPv6None) || address.IsIPv6LinkLocal
                || address.IsIPv6SiteLocal || address.IsIPv6Multicast || address.IsIPv6UniqueLocal)
            {
                return false;
            }

            var b = address.GetAddressBytes();
            // 64:ff9b::/96 translates to IPv4: judge the embedded address. 2001:db8::/32 is documentation.
            if (b[0] == 0x00 && b[1] == 0x64 && b[2] == 0xff && b[3] == 0x9b && b.AsSpan(4, 8).IndexOfAnyExcept((byte)0) < 0)
            {
                return IsPublic(new IPAddress(b.AsSpan(12, 4)));
            }
            return !(b[0] == 0x20 && b[1] == 0x01 && b[2] == 0x0d && b[3] == 0xb8);
        }

        return false;
    }
}
