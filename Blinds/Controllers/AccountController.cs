using Azure.Communication.Email;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using System.Security.Claims;
using System.Security.Cryptography;

namespace Blinds.Controllers;

/// <summary>Bind each short-lived challenge to the requesting browser and consume it once.</summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[AutoValidateAntiforgeryToken]
public sealed class AccountController(IMemoryCache cache, IConfiguration settings, IWebHostEnvironment env) : Controller
{
    private const string ChallengeCookie = "__Host-BlindsChallengeCookie";
    private static readonly object Gate = new();
    private sealed record Pending(string Email, string Code)
    {
        public int Attempts { get; set; }
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl)
    {
        ViewBag.ReturnUrl = returnUrl;
        return View();
    }

    [HttpPost, Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("login")]
    public async Task<IActionResult> Send(string? email, string? returnUrl)
    {
        ViewBag.ReturnUrl = returnUrl;
        email = email?.Trim().ToLowerInvariant();
        if (email is not { Length: > 3 and <= 254 } ||
            !System.Text.RegularExpressions.Regex.IsMatch(email, @"\A[a-z0-9_+.%'-]+@[a-z0-9-]+(\.[a-z0-9-]+)+\z") ||
            !System.Net.Mail.MailAddress.TryCreate(email, out var address) || address.Address != email)
            return Error("Enter a valid email address.");

        lock (Gate)
        {
            if (cache.TryGetValue("sent:" + email, out _))
                return Error("Please wait one minute before requesting another code.");
            cache.Set("sent:" + email, true, TimeSpan.FromMinutes(1));
        }
        var code = RandomNumberGenerator.GetInt32(1000000).ToString("D6");
        if (settings["Email:Connection"] is { Length: > 0 } connection &&
            settings["Email:Sender"] is { Length: > 0 } sender)
        {
            try
            {
                await new EmailClient(connection).SendAsync(Azure.WaitUntil.Started, new EmailMessage(sender, email, new EmailContent(
                    "Your Blinds sign-in code") { PlainText = $"Your code is {code}. It expires in 10 minutes. If you didn't request it, ignore this email." }));
            }
            catch (Azure.RequestFailedException) { return Error("Email delivery failed. Please try again later."); }
        }
        else if (AdminAccess.AllowsLocal(HttpContext, env.EnvironmentName, settings))
            Console.WriteLine($"Local development sign-in code: {code}");
        else return Error("Email sign-in is currently unavailable.");

        var key = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        cache.Set(key, new Pending(email, code), TimeSpan.FromMinutes(10));
        Response.Cookies.Append(ChallengeCookie, key, new CookieOptions {
            HttpOnly = true, Secure = true, SameSite = SameSiteMode.Lax, Path = "/", MaxAge = TimeSpan.FromMinutes(10)
        });
        ViewBag.Verify = true;
        return View("Login");
    }

    private IActionResult Error(string message)
    {
        ModelState.AddModelError("", message);
        return View("Login");
    }

    [HttpPost, Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("login")]
    public async Task<IActionResult> Verify(string? code, string? returnUrl)
    {
        ViewBag.ReturnUrl = returnUrl;
        var key = Request.Cookies[ChallengeCookie] ?? "";
        string email;
        lock (Gate)
        {
            if (cache.Get(key) is not Pending pending)
                return Error("Request a new code to continue.");
            if (pending.Code != code)
            {
                if (++pending.Attempts >= 5) cache.Remove(key);
                else ViewBag.Verify = true;
                return Error("Incorrect code. After five attempts you’ll need a new code.");
            }
            email = pending.Email;
            cache.Remove(key);
        }
        Response.Cookies.Delete(ChallengeCookie, new CookieOptions { Secure = true, Path = "/" });
        await HttpContext.SignInAsync("Customer", new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.Name, email)], "Customer")));
        return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl! : "/Blinds");
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync("Customer");
        return Redirect("/");
    }
}
