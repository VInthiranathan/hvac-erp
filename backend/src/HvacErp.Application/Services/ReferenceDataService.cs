using System.Linq.Expressions;
using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using HvacErp.Application.Common;
using HvacErp.Application.Dtos;
using HvacErp.Application.Interfaces;
using HvacErp.Domain.Entities;
using HvacErp.Domain.Enums;

namespace HvacErp.Application.Services;

/// <summary>
/// Default <see cref="IReferenceDataService"/>. Every row is the current tenant's (the context's
/// filters and write guard see to it), and whether a row is in use is asked of the tables that name
/// it: the installer's are tenant-wide line tables and memberships, the client source's the clients,
/// and the operator's the quotes, which are per store, hence the every-store rule on that delete.
/// </summary>
public class ReferenceDataService(IAppDbContext context, ICurrentUser currentUser) : IReferenceDataService
{
    private const string Operation = "manage the company's installers, operators and client sources";

    /// <summary>The highest crew number; crews are short numbers the calendar shows as lanes.</summary>
    public const int MaxCrew = 999;

    // ---- installers -------------------------------------------------------------------------

    /// <inheritdoc />
    public async Task<List<InstallerAdminDto>> GetInstallersAsync(CancellationToken cancellationToken = default)
    {
        EnsureAdmin();
        return await context.Installers.AsNoTracking()
            .OrderBy(i => i.Crew == null).ThenBy(i => i.Crew).ThenBy(i => i.Name).ThenBy(i => i.Id)
            .Select(InstallerToDto())
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<InstallerAdminDto> CreateInstallerAsync(UpsertInstallerRequest request, CancellationToken cancellationToken = default)
    {
        EnsureAdmin();
        var installer = new Installer();
        Apply(installer, request);
        context.Installers.Add(installer);
        await context.SaveChangesAsync(cancellationToken);
        return await GetInstallerAsync(installer.Id, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<InstallerAdminDto> UpdateInstallerAsync(int id, UpsertInstallerRequest request, CancellationToken cancellationToken = default)
    {
        EnsureAdmin();
        var installer = await context.Installers.FirstOrDefaultAsync(i => i.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Installer), id);
        Apply(installer, request);
        await context.SaveChangesAsync(cancellationToken);
        return await GetInstallerAsync(id, cancellationToken);
    }

    /// <inheritdoc />
    public async Task DeleteInstallerAsync(int id, CancellationToken cancellationToken = default)
    {
        EnsureAdmin();
        var installer = await context.Installers.FirstOrDefaultAsync(i => i.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Installer), id);

        if ((await GetInstallerAsync(id, cancellationToken)).InUse)
        {
            throw new ConflictException(
                $"{installer.Name} is named on installations, repair visits or a member's account. Deactivate them instead.");
        }

        context.Installers.Remove(installer);
        await context.SaveChangesAsync(cancellationToken);
    }

    private async Task<InstallerAdminDto> GetInstallerAsync(int id, CancellationToken cancellationToken) =>
        await context.Installers.AsNoTracking().Where(i => i.Id == id).Select(InstallerToDto()).FirstAsync(cancellationToken);

    private Expression<Func<Installer, InstallerAdminDto>> InstallerToDto() => i => new InstallerAdminDto(
        i.Id, i.Name, i.Mobile, i.Email, i.Department, i.Crew, i.Active,
        context.InstallationInstallers.Any(x => x.InstallerId == i.Id)
        || context.RepairScheduleEntries.Any(x => x.InstallerId == i.Id)
        || context.TenantMemberships.Any(m => m.InstallerId == i.Id));

    private static void Apply(Installer installer, UpsertInstallerRequest request)
    {
        if (request.Crew is < 1 or > MaxCrew)
        {
            throw new BusinessRuleException($"A crew is a number from 1 to {MaxCrew}, or none.");
        }

        installer.Name = Required(request.Name, "An installer needs a name.", "name", 100);
        installer.Mobile = Optional(request.Mobile, "mobile number", 30);
        installer.Email = OptionalEmail(request.Email, 150);
        installer.Department = Optional(request.Department, "department", 100);
        installer.Crew = request.Crew;
        installer.Active = request.Active;
    }

    // ---- operators --------------------------------------------------------------------------

    /// <inheritdoc />
    public async Task<List<OperatorAdminDto>> GetOperatorsAsync(CancellationToken cancellationToken = default)
    {
        EnsureAdmin();
        return await context.Operators.AsNoTracking()
            .OrderBy(o => o.Name).ThenBy(o => o.Id)
            .Select(OperatorToDto())
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<OperatorAdminDto> CreateOperatorAsync(UpsertOperatorRequest request, CancellationToken cancellationToken = default)
    {
        EnsureAdmin();
        var op = new Operator();
        await ApplyAsync(op, request, cancellationToken);
        context.Operators.Add(op);
        await context.SaveChangesAsync(cancellationToken);
        return await GetOperatorAsync(op.Id, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<OperatorAdminDto> UpdateOperatorAsync(int id, UpsertOperatorRequest request, CancellationToken cancellationToken = default)
    {
        EnsureAdmin();
        var op = await context.Operators.FirstOrDefaultAsync(o => o.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Operator), id);
        await ApplyAsync(op, request, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
        return await GetOperatorAsync(id, cancellationToken);
    }

    /// <inheritdoc />
    public async Task DeleteOperatorAsync(int id, CancellationToken cancellationToken = default)
    {
        EnsureAdmin();
        var op = await context.Operators.FirstOrDefaultAsync(o => o.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Operator), id);

        // Quotes are per store and the foreign key clears the operator rather than refusing, so a
        // quote in a store outside the request's view would silently lose its operator.
        await context.EnsureEveryStoreAsync("Deleting an operator", cancellationToken);
        if ((await GetOperatorAsync(id, cancellationToken)).InUse)
        {
            throw new ConflictException($"{op.Name} is named on quotes. Deactivate them instead.");
        }

        context.Operators.Remove(op);
        await context.SaveChangesAsync(cancellationToken);
    }

    private async Task<OperatorAdminDto> GetOperatorAsync(int id, CancellationToken cancellationToken) =>
        await context.Operators.AsNoTracking().Where(o => o.Id == id).Select(OperatorToDto()).FirstAsync(cancellationToken);

    private Expression<Func<Operator, OperatorAdminDto>> OperatorToDto() => o => new OperatorAdminDto(
        o.Id, o.Code, o.Name, o.Extension, o.Email, o.Active, context.Quotes.Any(q => q.OperatorId == o.Id));

    private async Task ApplyAsync(Operator op, UpsertOperatorRequest request, CancellationToken cancellationToken)
    {
        var code = Required(request.Code, "An operator needs a code.", "code", 50);
        if (await context.Operators.AnyAsync(o => o.Id != op.Id && o.Code.ToLower() == code.ToLower(), cancellationToken))
        {
            throw new ConflictException($"Another operator has the code '{code}'.");
        }

        if (request.Extension is < 0)
        {
            throw new BusinessRuleException("An extension is a positive number.");
        }

        op.Code = code;
        op.Name = Required(request.Name, "An operator needs a name.", "name", 100);
        op.Extension = request.Extension;
        op.Email = OptionalEmail(request.Email, 150);
        op.Active = request.Active;
    }

    // ---- client sources ---------------------------------------------------------------------

    /// <inheritdoc />
    public async Task<List<ClientSourceAdminDto>> GetClientSourcesAsync(CancellationToken cancellationToken = default)
    {
        EnsureAdmin();
        return await context.ClientSources.AsNoTracking()
            .OrderBy(s => s.Description).ThenBy(s => s.Id)
            .Select(SourceToDto())
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<ClientSourceAdminDto> CreateClientSourceAsync(UpsertClientSourceRequest request, CancellationToken cancellationToken = default)
    {
        EnsureAdmin();
        var source = new ClientSource();
        await ApplyAsync(source, request, cancellationToken);
        context.ClientSources.Add(source);
        await context.SaveChangesAsync(cancellationToken);
        return await GetClientSourceAsync(source.Id, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<ClientSourceAdminDto> UpdateClientSourceAsync(int id, UpsertClientSourceRequest request, CancellationToken cancellationToken = default)
    {
        EnsureAdmin();
        var source = await context.ClientSources.FirstOrDefaultAsync(s => s.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(ClientSource), id);
        await ApplyAsync(source, request, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
        return await GetClientSourceAsync(id, cancellationToken);
    }

    /// <inheritdoc />
    public async Task DeleteClientSourceAsync(int id, CancellationToken cancellationToken = default)
    {
        EnsureAdmin();
        var source = await context.ClientSources.FirstOrDefaultAsync(s => s.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(ClientSource), id);

        if ((await GetClientSourceAsync(id, cancellationToken)).InUse)
        {
            throw new ConflictException($"Clients came from '{source.Description}'. Deactivate it instead.");
        }

        context.ClientSources.Remove(source);
        await context.SaveChangesAsync(cancellationToken);
    }

    private async Task<ClientSourceAdminDto> GetClientSourceAsync(int id, CancellationToken cancellationToken) =>
        await context.ClientSources.AsNoTracking().Where(s => s.Id == id).Select(SourceToDto()).FirstAsync(cancellationToken);

    private Expression<Func<ClientSource, ClientSourceAdminDto>> SourceToDto() => s => new ClientSourceAdminDto(
        s.Id, s.Description, s.Active, context.Clients.Any(c => c.SourceId == s.Id));

    private async Task ApplyAsync(ClientSource source, UpsertClientSourceRequest request, CancellationToken cancellationToken)
    {
        var description = Required(request.Description, "A client source needs a description.", "description", 150);
        if (await context.ClientSources.AnyAsync(
                s => s.Id != source.Id && s.Description.ToLower() == description.ToLower(), cancellationToken))
        {
            throw new ConflictException($"There is already a client source called '{description}'.");
        }

        source.Description = description;
        source.Active = request.Active;
    }

    // ---- shared -----------------------------------------------------------------------------

    private void EnsureAdmin() => currentUser.EnsureInRole(Operation, UserRole.Admin);

    private static string Required(string? value, string missing, string what, int maxLength) =>
        Optional(value, what, maxLength) ?? throw new BusinessRuleException(missing);

    private static string? Optional(string? value, string what, int maxLength)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }
        if (trimmed.Length > maxLength)
        {
            throw new BusinessRuleException($"The {what} is longer than {maxLength} characters.");
        }
        return trimmed;
    }

    private static string? OptionalEmail(string? value, int maxLength)
    {
        var email = Optional(value, "e-mail address", maxLength);
        if (email is not null && (!MailAddress.TryCreate(email, out var parsed) || parsed.Address != email))
        {
            throw new BusinessRuleException("Enter a valid e-mail address.");
        }
        return email;
    }
}
