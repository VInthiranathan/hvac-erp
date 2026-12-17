using HvacErp.Application.Dtos;

namespace HvacErp.Application.Interfaces;

/// <summary>A client's rights over their data: access (export).</summary>
public interface IClientDataService
{
    /// <summary>
    /// Everything held about one client (<see cref="ClientDataExportDto"/>), recorded in the audit trail
    /// as an export. The caller must work in every store of the company, so nothing is left out; 400
    /// otherwise, 404 when the client does not exist.
    /// </summary>
    Task<ClientDataExportDto> ExportAsync(int clientId, CancellationToken cancellationToken = default);
}
