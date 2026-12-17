namespace HvacErp.Application.Dtos;

/// <summary>
/// An installer as the company's Admin manages them. <paramref name="InUse"/>: some installation,
/// repair visit or member names them, so they can be deactivated but not deleted.
/// </summary>
public record InstallerAdminDto(
    int Id, string Name, string? Mobile, string? Email, string? Department, int? Crew, bool Active, bool InUse);

/// <summary>Adds or edits an installer. <paramref name="Crew"/>: 1–999, or none.</summary>
public record UpsertInstallerRequest(
    string Name, string? Mobile, string? Email, string? Department, int? Crew, bool Active = true);

/// <summary>An operator as the company's Admin manages them; <paramref name="InUse"/>: some quote names them.</summary>
public record OperatorAdminDto(
    int Id, string Code, string Name, int? Extension, string? Email, bool Active, bool InUse);

/// <summary>Adds or edits an operator. <paramref name="Code"/> is unique within the company.</summary>
public record UpsertOperatorRequest(string Code, string Name, int? Extension, string? Email, bool Active = true);

/// <summary>A client source as the company's Admin manages it; <paramref name="InUse"/>: some client names it.</summary>
public record ClientSourceAdminDto(int Id, string Description, bool Active, bool InUse);

/// <summary>Adds or edits a client source. <paramref name="Description"/> is unique within the company.</summary>
public record UpsertClientSourceRequest(string Description, bool Active = true);
