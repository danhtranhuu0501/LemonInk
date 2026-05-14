using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ZenRead.DTOs;
using ZenRead.Services;

namespace ZenRead.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    [HttpPost("register")]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> Register([FromBody] RegisterRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
        {
            return BadRequest(new ApiErrorResponse(false, "Email và mật khẩu không được để trống"));
        }

        if (request.Password.Length < 6)
        {
            return BadRequest(new ApiErrorResponse(false, "Mật khẩu phải có ít nhất 6 ký tự"));
        }

        var result = await _authService.RegisterAsync(request);

        if (result == null)
        {
            return Conflict(new ApiErrorResponse(false, "Email đã được sử dụng"));
        }

        return Ok(new ApiResponse<AuthResponse>(true, "Đăng ký thành công", result));
    }

    [HttpPost("login")]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> Login([FromBody] LoginRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
        {
            return BadRequest(new ApiErrorResponse(false, "Email và mật khẩu không được để trống"));
        }

        var result = await _authService.LoginAsync(request);

        if (result == null)
        {
            return Unauthorized(new ApiErrorResponse(false, "Email hoặc mật khẩu không đúng"));
        }

        return Ok(new ApiResponse<AuthResponse>(true, "Đăng nhập thành công", result));
    }

    [HttpPost("refresh")]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> RefreshToken([FromBody] RefreshTokenRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            return BadRequest(new ApiErrorResponse(false, "Refresh token không hợp lệ"));
        }

        var result = await _authService.RefreshTokenAsync(request.RefreshToken);

        if (result == null)
        {
            return Unauthorized(new ApiErrorResponse(false, "Refresh token không hợp lệ hoặc đã hết hạn"));
        }

        return Ok(new ApiResponse<AuthResponse>(true, "Token được làm mới thành công", result));
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<UserDto>>> GetCurrentUser()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out var userId))
        {
            return Unauthorized(new ApiErrorResponse(false, "Token không hợp lệ"));
        }

        var user = await _authService.GetUserByIdAsync(userId);
        if (user == null)
        {
            return NotFound(new ApiErrorResponse(false, "Không tìm thấy người dùng"));
        }

        return Ok(new ApiResponse<UserDto>(true, null, user));
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<bool>>> Logout([FromBody] RefreshTokenRequest request)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out var userId))
        {
            return Unauthorized(new ApiErrorResponse(false, "Token không hợp lệ"));
        }

        await _authService.LogoutAsync(userId, request.RefreshToken);
        return Ok(new ApiResponse<bool>(true, "Đăng xuất thành công", true));
    }

    [HttpPost("external")]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> ExternalLogin([FromBody] ExternalLoginRequest request)
    {
        var provider = request.Provider?.ToLower();
        if (provider != "google" && provider != "apple")
        {
            return BadRequest(new ApiErrorResponse(false, "Provider không được hỗ trợ"));
        }

        var email = provider == "google" ? "google@lemonink.app" : "apple@lemonink.app";
        var name = provider == "google" ? "Google User" : "Apple User";

        // Check if user exists
        var existingUser = await _authService.ValidateExternalUserAsync(provider, email);
        
        if (existingUser != null)
        {
            existingUser.LastLoginAt = DateTime.UtcNow;
            // Need to implement UpdateUser in AuthService or handle here
        }

        // For demo: Create user if not exists or return mock response
        var registerRequest = new RegisterRequest(name, email, "");
        var result = await _authService.RegisterAsync(registerRequest);

        if (result == null)
        {
            // User exists, try to login
            var loginRequest = new LoginRequest(email, "external");
            result = await _authService.LoginAsync(loginRequest);
        }

        if (result == null)
        {
            return StatusCode(500, new ApiErrorResponse(false, "Lỗi khi xử lý đăng nhập"));
        }

        return Ok(new ApiResponse<AuthResponse>(true, "Đăng nhập thành công", result));
    }
}
