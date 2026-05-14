using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ZenRead.DTOs;
using ZenRead.Services;

namespace ZenRead.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class NotesController : ControllerBase
{
    private readonly INoteService _noteService;

    public NotesController(INoteService noteService)
    {
        _noteService = noteService;
    }

    private int GetUserId()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return int.TryParse(userIdClaim, out var userId) ? userId : 0;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<NoteDto>>>> GetNotes([FromQuery] int? bookId = null)
    {
        var userId = GetUserId();
        if (userId == 0)
        {
            return Unauthorized(new ApiErrorResponse(false, "Token không hợp lệ"));
        }

        List<NoteDto> notes;
        if (bookId.HasValue)
        {
            notes = await _noteService.GetNotesByBookAsync(userId, bookId.Value);
        }
        else
        {
            notes = await _noteService.GetAllNotesAsync(userId);
        }

        return Ok(new ApiResponse<List<NoteDto>>(true, null, notes));
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<ApiResponse<NoteDto>>> GetNote(int id)
    {
        var userId = GetUserId();
        if (userId == 0)
        {
            return Unauthorized(new ApiErrorResponse(false, "Token không hợp lệ"));
        }

        var note = await _noteService.GetNoteByIdAsync(id, userId);
        
        if (note == null)
        {
            return NotFound(new ApiErrorResponse(false, "Không tìm thấy ghi chú"));
        }

        return Ok(new ApiResponse<NoteDto>(true, null, note));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<NoteDto>>> CreateNote([FromBody] CreateNoteRequest request)
    {
        var userId = GetUserId();
        if (userId == 0)
        {
            return Unauthorized(new ApiErrorResponse(false, "Token không hợp lệ"));
        }

        try
        {
            var note = await _noteService.CreateNoteAsync(userId, request);
            return Created($"/api/notes/{note.Id}", 
                new ApiResponse<NoteDto>(true, "Ghi chú đã được tạo", note));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new ApiErrorResponse(false, ex.Message));
        }
    }

    [HttpPut("{id}")]
    public async Task<ActionResult<ApiResponse<NoteDto>>> UpdateNote(int id, [FromBody] UpdateNoteRequest request)
    {
        var userId = GetUserId();
        if (userId == 0)
        {
            return Unauthorized(new ApiErrorResponse(false, "Token không hợp lệ"));
        }

        var note = await _noteService.UpdateNoteAsync(id, userId, request);
        
        if (note == null)
        {
            return NotFound(new ApiErrorResponse(false, "Không tìm thấy ghi chú"));
        }

        return Ok(new ApiResponse<NoteDto>(true, "Ghi chú đã được cập nhật", note));
    }

    [HttpDelete("{id}")]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteNote(int id)
    {
        var userId = GetUserId();
        if (userId == 0)
        {
            return Unauthorized(new ApiErrorResponse(false, "Token không hợp lệ"));
        }

        var result = await _noteService.DeleteNoteAsync(id, userId);
        
        if (!result)
        {
            return NotFound(new ApiErrorResponse(false, "Không tìm thấy ghi chú"));
        }

        return Ok(new ApiResponse<bool>(true, "Ghi chú đã được xóa", true));
    }
}
