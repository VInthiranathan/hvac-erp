using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using HvacErp.Application.Modules;

namespace HvacErp.Api.Modules;

/// <summary>
/// Marks a controller or action as part of a switchable module (<see cref="AppModules"/>): while the
/// deployment switches the module off (<c>Modules:Disabled</c>), <see cref="ModuleSwitchFilter"/>
/// answers 404 before the action runs, after authentication and authorization.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false)]
public sealed class RequiresModuleAttribute(string module) : Attribute
{
    /// <summary>The <see cref="AppModules"/> name.</summary>
    public string Module { get; } = module;
}

/// <summary>Refuses the endpoints of switched-off modules (a global MVC filter); see <see cref="RequiresModuleAttribute"/>.</summary>
public sealed class ModuleSwitchFilter(IModuleSwitches modules) : IResourceFilter
{
    /// <inheritdoc />
    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        foreach (var required in context.ActionDescriptor.EndpointMetadata.OfType<RequiresModuleAttribute>())
        {
            if (!modules.IsEnabled(required.Module))
            {
                // The problem shape ApiExceptionHandler gives every other 404.
                context.Result = new ObjectResult(new ProblemDetails
                {
                    Status = StatusCodes.Status404NotFound,
                    Title = "Module switched off",
                    Detail = $"The {required.Module} module is switched off on this deployment.",
                    Extensions = { ["correlationId"] = context.HttpContext.TraceIdentifier, ["module"] = required.Module },
                })
                { StatusCode = StatusCodes.Status404NotFound };
                return;
            }
        }
    }

    /// <inheritdoc />
    public void OnResourceExecuted(ResourceExecutedContext context)
    {
    }
}
