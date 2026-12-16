using HvacErp.Application.Erp;

namespace HvacErp.Infrastructure.Erp;

/// <summary>
/// The registered <see cref="IErpConnector"/>s by name. Adding a kind of ERP means registering another
/// connector; which one a company uses is its connection's provider.
/// </summary>
public sealed class ErpConnectorResolver(IEnumerable<IErpConnector> connectors) : IErpConnectorResolver
{
    /// <inheritdoc />
    public IErpConnector? ByName(string name) =>
        connectors.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
}
