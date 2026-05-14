using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ZenRead.DTOs;
using ZenRead.Services;

namespace ZenRead.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class BookmarksController : ControllerBase
{
    private readonly IBookmarkService _bookmarkService;

    public BookmarksController(IBookmarkService bookmarkService)
    {
        _bookmarkService = bookmarkService;
    }

    private int GetUserId()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return int.TryParse(userIdClaim, out var userId) ? userId : 0;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<BookmarkPageDto>>> GetBookmarks(
        [FromQuery] string? filter = null,
        [FromQuery] string? search = null,
        [FromQuery] string sort = "default")
    {
        var userId = GetUserId();
        if (userId == 0)
        {
            return Unauthorized(new ApiErrorResponse(false, "Token không hợp lệ"));
        }

        var result = await _bookmarkService.GetUserBookmarksAsync(userId, filter, search, sort);
        return Ok(new ApiResponse<BookmarkPageDto>(true, null, result));
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<ApiResponse<BookmarkDto>>> GetBookmark(int id)
    {
        var userId = GetUserId();
        if (userId == 0)
        {
            return Unauthorized(new ApiErrorResponse(false, "Token không hợp lệ"));
        }

        var bookmark = await _bookmarkService.GetBookmarkByIdAsync(id, userId);
        
        if (bookmark == null)
        {
            return NotFound(new ApiErrorResponse(false, "Không tìm thấy bookmark"));
        }

        return Ok(new ApiResponse<BookmarkDto>(true, null, bookmark));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<BookmarkDto>>> CreateBookmark([FromBody] CreateBookmarkRequest request)
    {
        var userId = GetUserId();
        if (userId == 0)
        {
            return Unauthorized(new ApiErrorResponse(false, "Token không hợp lệ"));
        }

        try
        {
            var bookmark = await _bookmarkService.CreateBookmarkAsync(userId, request);
            return Created($"/api/bookmarks/{bookmark.Id}", 
                new ApiResponse<BookmarkDto>(true, "Bookmark đã được tạo", bookmark));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new ApiErrorResponse(false, ex.Message));
        }
    }

    [HttpPut("{id}")]
    public async Task<ActionResult<ApiResponse<BookmarkDto>>> UpdateBookmark(int id, [FromBody] UpdateBookmarkRequest request)
    {
        var userId = GetUserId();
        if (userId == 0)
        {
            return Unauthorized(new ApiErrorResponse(false, "Token không hợp lệ"));
        }

        var bookmark = await _bookmarkService.UpdateBookmarkAsync(id, userId, request);
        
        if (bookmark == null)
        {
            return NotFound(new ApiErrorResponse(false, "Không tìm thấy bookmark"));
        }

        return Ok(new ApiResponse<BookmarkDto>(true, "Bookmark đã được cập nhật", bookmark));
    }

    [HttpDelete("{id}")]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteBookmark(int id)
    {
        var userId = GetUserId();
        if (userId == 0)
        {
            return Unauthorized(new ApiErrorResponse(false, "Token không hợp lệ"));
        }

        var result = await _bookmarkService.DeleteBookmarkAsync(id, userId);
        
        if (!result)
        {
            return NotFound(new ApiErrorResponse(false, "Không tìm thấy bookmark"));
        }

        return Ok(new ApiResponse<bool>(true, "Bookmark đã được xóa", true));
    }
}
