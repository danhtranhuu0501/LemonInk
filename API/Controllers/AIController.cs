using Microsoft.AspNetCore.Mvc;
using ZenRead.DTOs;
using ZenRead.Services;

namespace ZenRead.API.Controllers;

[ApiController]
[Route("api/ai")]
public class AIController : ControllerBase
{
    private readonly IAIService _aiService;

    public AIController(IAIService aiService)
    {
        _aiService = aiService;
    }

    [HttpPost("summarize")]
    public async Task<ActionResult<ApiResponse<AiSummaryResponse>>> Summarize([FromBody] AiSummaryRequest request, CancellationToken cancellationToken)
    {
        if (request.BookId <= 0)
        {
            return BadRequest(new ApiErrorResponse(false, "BookId không hợp lệ"));
        }

        try
        {
            var result = await _aiService.SummarizeBookAsync(request.BookId, cancellationToken);
            return Ok(new ApiResponse<AiSummaryResponse>(true, null, result));
        }
        catch (KeyNotFoundException)
        {
            return NotFound(new ApiErrorResponse(false, "Không tìm thấy truyện"));
        }
        catch (InvalidOperationException ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new ApiErrorResponse(false, ex.Message));
        }
    }

    [HttpPost("chat")]
    public async Task<ActionResult<ApiResponse<AiChatResponse>>> Chat([FromBody] AiChatRequest request, CancellationToken cancellationToken)
    {
        if (request.BookId <= 0)
        {
            return BadRequest(new ApiErrorResponse(false, "BookId không hợp lệ"));
        }

        if (string.IsNullOrWhiteSpace(request.Question))
        {
            return BadRequest(new ApiErrorResponse(false, "Câu hỏi không được để trống"));
        }

        try
        {
            var result = await _aiService.ChatAsync(request, cancellationToken);
            return Ok(new ApiResponse<AiChatResponse>(true, null, result));
        }
        catch (KeyNotFoundException)
        {
            return NotFound(new ApiErrorResponse(false, "Không tìm thấy truyện"));
        }
        catch (InvalidOperationException ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new ApiErrorResponse(false, ex.Message));
        }
    }
}
