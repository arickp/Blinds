using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;

namespace Blinds.Controllers;

/// <summary>Persists the chosen display culture across quote and status requests.</summary>
[Route("language")]
public class LanguageController : Controller
{
    [HttpGet("{culture}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Set(string culture, string? returnUrl)
    {
        if (culture is not ("en" or "fr" or "de" or "es"))
            return BadRequest();

        Response.Cookies.Append(CookieRequestCultureProvider.DefaultCookieName,
            CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(culture)),
            new CookieOptions { Expires = DateTimeOffset.UtcNow.AddYears(1), HttpOnly = true,
                SameSite = SameSiteMode.Lax, Secure = Request.IsHttps, Path = "/" });
        return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl! : "/");
    }
}
