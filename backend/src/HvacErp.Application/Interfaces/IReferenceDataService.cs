using HvacErp.Application.Dtos;

namespace HvacErp.Application.Interfaces;

/// <summary>
/// The company's reference data that its Admin keeps up to date in-app: installers and their crews,
/// sales operators, client sources. Deactivate, never delete, what a record names: delete is refused
/// (409) while anything does.
/// </summary>
public interface IReferenceDataService
{
    /// <summary>Every installer, inactive ones included, by crew then name.</summary>
    Task<List<InstallerAdminDto>> GetInstallersAsync(CancellationToken cancellationToken = default);

    /// <summary>Adds an installer.</summary>
    Task<InstallerAdminDto> CreateInstallerAsync(UpsertInstallerRequest request, CancellationToken cancellationToken = default);

    /// <summary>Edits an installer, including their crew and whether they are offered.</summary>
    Task<InstallerAdminDto> UpdateInstallerAsync(int id, UpsertInstallerRequest request, CancellationToken cancellationToken = default);

    /// <summary>Deletes an installer nothing names; 409 otherwise.</summary>
    Task DeleteInstallerAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Every operator, inactive ones included, by name.</summary>
    Task<List<OperatorAdminDto>> GetOperatorsAsync(CancellationToken cancellationToken = default);

    /// <summary>Adds an operator; 409 when the code is taken.</summary>
    Task<OperatorAdminDto> CreateOperatorAsync(UpsertOperatorRequest request, CancellationToken cancellationToken = default);

    /// <summary>Edits an operator; 409 when the new code is taken.</summary>
    Task<OperatorAdminDto> UpdateOperatorAsync(int id, UpsertOperatorRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes an operator no quote names; 409 otherwise. Quotes are per store, so the request must see
    /// every store of the company (400 otherwise).
    /// </summary>
    Task DeleteOperatorAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Every client source, inactive ones included, by description.</summary>
    Task<List<ClientSourceAdminDto>> GetClientSourcesAsync(CancellationToken cancellationToken = default);

    /// <summary>Adds a client source; 409 when the description is taken.</summary>
    Task<ClientSourceAdminDto> CreateClientSourceAsync(UpsertClientSourceRequest request, CancellationToken cancellationToken = default);

    /// <summary>Edits a client source; 409 when the new description is taken.</summary>
    Task<ClientSourceAdminDto> UpdateClientSourceAsync(int id, UpsertClientSourceRequest request, CancellationToken cancellationToken = default);

    /// <summary>Deletes a client source no client names; 409 otherwise.</summary>
    Task DeleteClientSourceAsync(int id, CancellationToken cancellationToken = default);
}
