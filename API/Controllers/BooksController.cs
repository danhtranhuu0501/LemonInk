using Microsoft.AspNetCore.Mvc;
using ZenRead.DTOs;
using ZenRead.Services;

namespace ZenRead.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class BooksController : ControllerBase
{
    private readonly IBookService _bookService;

    public BooksController(IBookService bookService)
    {
        _bookService = bookService;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<BookListDto>>> GetBooks(
        [FromQuery] string? category = null,
        [FromQuery] string? search = null,
        [FromQuery] string sort = "default",
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 12)
    {
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 12;
        if (pageSize > 50) pageSize = 50;

        var result = await _bookService.GetBooksAsync(category, search, sort, page, pageSize);
        return Ok(new ApiResponse<BookListDto>(true, null, result));
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<ApiResponse<BookDetailDto>>> GetBook(int id)
    {
        var book = await _bookService.GetBookByIdAsync(id);
        
        if (book == null)
        {
            return NotFound(new ApiErrorResponse(false, "Không tìm thấy sách"));
        }

        return Ok(new ApiResponse<BookDetailDto>(true, null, book));
    }

    [HttpGet("featured")]
    public async Task<ActionResult<ApiResponse<List<BookDto>>>> GetFeaturedBooks()
    {
        var books = await _bookService.GetFeaturedBooksAsync();
        return Ok(new ApiResponse<List<BookDto>>(true, null, books));
    }

    [HttpGet("recent")]
    public async Task<ActionResult<ApiResponse<List<BookDto>>>> GetRecentBooks([FromQuery] int count = 10)
    {
        if (count < 1) count = 10;
        if (count > 50) count = 50;

        var books = await _bookService.GetRecentBooksAsync(count);
        return Ok(new ApiResponse<List<BookDto>>(true, null, books));
    }

    [HttpGet("search")]
    public async Task<ActionResult<ApiResponse<List<BookDto>>>> SearchBooks([FromQuery] string q)
    {
        if (string.IsNullOrWhiteSpace(q))
        {
            return BadRequest(new ApiErrorResponse(false, "Từ khóa tìm kiếm không được để trống"));
        }

        var books = await _bookService.SearchBooksAsync(q);
        return Ok(new ApiResponse<List<BookDto>>(true, null, books));
    }

    [HttpGet("categories")]
    public async Task<ActionResult<ApiResponse<List<string>>>> GetCategories()
    {
        var categories = await _bookService.GetCategoriesAsync();
        
        // Add "Tất cả" at the beginning
        var result = new List<string> { "Tất cả" };
        result.AddRange(categories);
        
        return Ok(new ApiResponse<List<string>>(true, null, result));
    }
}
