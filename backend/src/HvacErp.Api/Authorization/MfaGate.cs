using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using HvacErp.Application.Common;

namespace HvacErp.Api.Authorization;

/// <summary>
/// Turns away a session that still owes a second factor (<see cref="AppClaimTypes.MfaRequired"/>,
/// set at sign-in resolution) with a 403 the SPA recognises: <c>{"mfa": "verify" | "enrol"}</c>.
/// The principal carries no role or tenant anyway, so policies would refuse it; this answer only
/// tells the browser what to ask for instead of a generic "not allowed". Anonymous endpoints
/// (branding, health) still answer.
/// </summary>
public static class MfaGate
{
    /// <summary>Adds the gate; place it after authentication.</summary>
    public static IApplicationBuilder UseMfaGate(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        var owed = context.User.FindFirstValue(AppClaimTypes.MfaRequired);
        if (owed is null || context.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is not null)
        {
            await next(context);
            return;
        }

        await Results.Problem(
                title: owed == AppClaimTypes.MfaEnrol
                    ? "Set up an authenticator app to continue."
                    : "Enter the code from your authenticator app to continue.",
                statusCode: StatusCodes.Status403Forbidden,
                extensions: new Dictionary<string, object?> { ["mfa"] = owed })
            .ExecuteAsync(context);
    });
}
