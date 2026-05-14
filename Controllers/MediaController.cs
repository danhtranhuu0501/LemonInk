using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ZenRead.Data;
using ZenRead.Entities;

namespace ZenRead.Controllers;

public class MediaController : Controller
{
    private readonly AppDbContext _context;

    public MediaController(AppDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> Cover(int id, CancellationToken cancellationToken)
    {
        Book? book;
        try
        {
            book = await _context.Books
                .AsNoTracking()
                .FirstOrDefaultAsync(b => b.Id == id, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new EmptyResult();
        }

        if (book?.CoverImageData == null)
        {
            return NotFound();
        }

        return File(book.CoverImageData, book.CoverImageContentType ?? "image/jpeg");
    }

    [HttpGet]
    public async Task<IActionResult> Pdf(int id, bool download = false, CancellationToken cancellationToken = default)
    {
        Book? book;
        try
        {
            book = await _context.Books
                .AsNoTracking()
                .FirstOrDefaultAsync(b => b.Id == id, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new EmptyResult();
        }

        if (book?.PdfData == null)
        {
            return NotFound();
        }

        var contentType = book.PdfContentType ?? "application/pdf";
        Response.Headers.CacheControl = "no-store, no-cache, max-age=0";
        Response.Headers.Pragma = "no-cache";
        Response.Headers.Expires = "0";
        return download
            ? File(book.PdfData, contentType, book.PdfFileName ?? $"book-{id}.pdf")
            : File(book.PdfData, contentType);
    }
}
