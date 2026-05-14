using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using ZenRead.DTOs;
using ZenRead.Services;

namespace ZenRead.Controllers;

public class AccountController : Controller
{
    private readonly IAuthService _authService;
    private readonly IConfiguration _configuration;

    public AccountController(IAuthService authService, IConfiguration configuration)
    {
        _authService = authService;
        _configuration = configuration;
    }

    public IActionResult Login()
    {
        if (Request.Cookies.ContainsKey("zen_user") && Request.Cookies.ContainsKey("zen_access_token"))
            return RedirectToAction("Index", "Home");

        return View();
    }

    [HttpPost]
    public async Task<IActionResult> Login(string email, string password)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            ViewData["Error"] = "Vui lòng nhập đầy đủ email và mật khẩu.";
            return View();
        }

        var result = await _authService.LoginAsync(new LoginRequest(email, password));

        if (result == null)
        {
            ViewData["Error"] = "Email hoặc mật khẩu không đúng.";
            return View();
        }

        SetAuthCookies(result);
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public async Task<IActionResult> ExternalLogin(string provider)
    {
        if (Request.Cookies.ContainsKey("zen_user") && Request.Cookies.ContainsKey("zen_access_token"))
            return RedirectToAction("Index", "Home");

        var normalizedProvider = (provider ?? string.Empty).Trim().ToLowerInvariant();
        if (normalizedProvider != "google" && normalizedProvider != "apple")
            return RedirectToAction("Login");

        // Call API for external login
        var httpClient = HttpContext.RequestServices.GetRequiredService<IHttpClientFactory>().CreateClient();
        var baseUrl = $"{Request.Scheme}://{Request.Host}";
        httpClient.BaseAddress = new Uri(baseUrl);

        try
        {
            var response = await httpClient.PostAsJsonAsync("/api/auth/external", new ExternalLoginRequest(normalizedProvider));

            if (response.IsSuccessStatusCode)
            {
                var apiResponse = await response.Content.ReadFromJsonAsync<ApiResponse<AuthResponse>>();
                if (apiResponse?.Success == true && apiResponse.Data != null)
                {
                    SetAuthCookies(apiResponse.Data);
                    return RedirectToAction("Index", "Home");
                }
            }
        }
        catch
        {
            // Fallback: create mock session for external login
        }

        // Fallback: mock external login
        var displayName = normalizedProvider == "google" ? "Google Reader" : "Apple Reader";
        var mockEmail = normalizedProvider == "google" ? "google@lemonink.app" : "apple@lemonink.app";

        var cookieOptions = new CookieOptions
        {
            Expires = DateTimeOffset.Now.AddDays(7),
            HttpOnly = true,
            IsEssential = true
        };

        Response.Cookies.Append("zen_user", displayName, cookieOptions);
        Response.Cookies.Append("zen_email", mockEmail, cookieOptions);
        Response.Cookies.Append("zen_auth_provider", normalizedProvider, cookieOptions);

        return RedirectToAction("Index", "Home");
    }

    public IActionResult Register()
    {
        if (Request.Cookies.ContainsKey("zen_user") && Request.Cookies.ContainsKey("zen_access_token"))
            return RedirectToAction("Index", "Home");

        return View();
    }

    [HttpPost]
    public async Task<IActionResult> Register(string fullName, string email, string password)
    {
        if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            ViewData["Error"] = "Vui lòng nhập đầy đủ thông tin.";
            return View();
        }

        if (password.Length < 6)
        {
            ViewData["Error"] = "Mật khẩu phải có ít nhất 6 ký tự.";
            return View();
        }

        var result = await _authService.RegisterAsync(new RegisterRequest(fullName, email, password));

        if (result == null)
        {
            ViewData["Error"] = "Email đã được sử dụng.";
            return View();
        }

        SetAuthCookies(result);
        return RedirectToAction("Index", "Home");
    }

    public IActionResult Profile()
    {
        if (!Request.Cookies.ContainsKey("zen_user"))
            return RedirectToAction("Login");

        ViewData["UserName"] = Request.Cookies["zen_user"];
        ViewData["UserEmail"] = Request.Cookies["zen_email"];
        return View();
    }

    public IActionResult Logout()
    {
        // Try to logout from API
        var token = Request.Cookies["zen_refresh_token"];
        if (!string.IsNullOrEmpty(token))
        {
            _ = _authService.LogoutAsync(GetUserIdFromCookie(), token);
        }

        ClearAuthCookies();
        return RedirectToAction("Login");
    }

    private void SetAuthCookies(AuthResponse authResult)
    {
        var cookieOptions = new CookieOptions
        {
            Expires = DateTimeOffset.Now.AddDays(7),
            HttpOnly = true,
            IsEssential = true,
            SameSite = SameSiteMode.Lax
        };

        var tokenCookieOptions = new CookieOptions
        {
            Expires = DateTimeOffset.Now.AddMinutes(60),
            HttpOnly = true,
            IsEssential = true,
            SameSite = SameSiteMode.Lax
        };

        Response.Cookies.Append("zen_user", authResult.FullName, cookieOptions);
        Response.Cookies.Append("zen_email", authResult.Email, cookieOptions);
        Response.Cookies.Append("zen_user_id", authResult.UserId.ToString(), cookieOptions);
        Response.Cookies.Append("zen_user_role", authResult.Role, cookieOptions);
        Response.Cookies.Append("zen_access_token", authResult.AccessToken, tokenCookieOptions);
        Response.Cookies.Append("zen_refresh_token", authResult.RefreshToken, cookieOptions);
    }

    private void ClearAuthCookies()
    {
        Response.Cookies.Delete("zen_user");
        Response.Cookies.Delete("zen_email");
        Response.Cookies.Delete("zen_user_id");
        Response.Cookies.Delete("zen_user_role");
        Response.Cookies.Delete("zen_access_token");
        Response.Cookies.Delete("zen_refresh_token");
        Response.Cookies.Delete("zen_auth_provider");
    }

    private int GetUserIdFromCookie()
    {
        if (Request.Cookies.TryGetValue("zen_user_id", out var userIdStr) && int.TryParse(userIdStr, out var userId))
        {
            return userId;
        }
        return 0;
    }
}
