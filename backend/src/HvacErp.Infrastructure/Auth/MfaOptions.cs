namespace HvacErp.Infrastructure.Auth;

/// <summary>Second-factor sign-in rules (section <c>Auth</c>).</summary>
public sealed class MfaOptions
{
    /// <summary>Configuration section.</summary>
    public const string Section = "Auth";

    /// <summary>
    /// When true, a tenant Admin or a platform administrator must enrol an authenticator app (TOTP)
    /// and use it at every sign-in before the API serves them. Everybody else may enrol by choice;
    /// once they have, their own factor is always required. Default false.
    /// </summary>
    public bool RequireMfaForAdmins { get; set; }
}
