using Blinds.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Blinds.Controllers;

/// <summary>Checks the trusted tenant and administrator identity before any settings action runs.</summary>
public abstract class AdminController(BlindsDbContext db, IConfiguration config) : Controller
{
    protected IConfiguration SettingsConfig => config;
    protected BlindsDbContext Db { get; } = db;

    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var access = HttpContext.RequestServices.GetRequiredService<AdminAccess>();
        if (!await access.IsAdminAsync(HttpContext, provision: true))
        {
            context.Result = NotAuthorized(access.IsAppService);
            return;
        }

        await next();
    }

    private IActionResult NotAuthorized(bool isAppService)
    {
        if (isAppService && !Request.Headers.ContainsKey("X-MS-CLIENT-PRINCIPAL"))
            return LocalRedirect("/.auth/login/aad?post_login_redirect_uri=" + Uri.EscapeDataString(Request.Path));

        return StatusCode(StatusCodes.Status403Forbidden);
    }
}
