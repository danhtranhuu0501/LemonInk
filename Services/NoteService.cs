using Microsoft.EntityFrameworkCore;
using ZenRead.Data;
using ZenRead.DTOs;
using ZenRead.Entities;

namespace ZenRead.Services;

public interface INoteService
{
    Task<List<NoteDto>> GetNotesByBookAsync(int userId, int bookId);
    Task<List<NoteDto>> GetAllNotesAsync(int userId);
    Task<NoteDto?> GetNoteByIdAsync(int noteId, int userId);
    Task<NoteDto> CreateNoteAsync(int userId, CreateNoteRequest request);
    Task<NoteDto?> UpdateNoteAsync(int noteId, int userId, UpdateNoteRequest request);
    Task<bool> DeleteNoteAsync(int noteId, int userId);
}

public class NoteService : INoteService
{
    private readonly AppDbContext _context;

    public NoteService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<List<NoteDto>> GetNotesByBookAsync(int userId, int bookId)
    {
        return await _context.Notes
            .Include(n => n.Book)
            .Where(n => n.UserId == userId && n.BookId == bookId)
            .OrderByDescending(n => n.CreatedAt)
            .Select(n => new NoteDto(
                n.Id,
                n.BookId,
                n.Book!.Title,
                n.ChapterNumber,
                n.Content,
                n.CreatedAt,
                n.UpdatedAt
            ))
            .ToListAsync();
    }

    public async Task<List<NoteDto>> GetAllNotesAsync(int userId)
    {
        return await _context.Notes
            .Include(n => n.Book)
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt)
            .Select(n => new NoteDto(
                n.Id,
                n.BookId,
                n.Book!.Title,
                n.ChapterNumber,
                n.Content,
                n.CreatedAt,
                n.UpdatedAt
            ))
            .ToListAsync();
    }

    public async Task<NoteDto?> GetNoteByIdAsync(int noteId, int userId)
    {
        var note = await _context.Notes
            .Include(n => n.Book)
            .FirstOrDefaultAsync(n => n.Id == noteId && n.UserId == userId);

        if (note == null) return null;

        return new NoteDto(
            note.Id,
            note.BookId,
            note.Book!.Title,
            note.ChapterNumber,
            note.Content,
            note.CreatedAt,
            note.UpdatedAt
        );
    }

    public async Task<NoteDto> CreateNoteAsync(int userId, CreateNoteRequest request)
    {
        var book = await _context.Books.FindAsync(request.BookId);
        if (book == null)
        {
            throw new InvalidOperationException("Book not found");
        }

        var note = new Note
        {
            UserId = userId,
            BookId = request.BookId,
            ChapterNumber = request.ChapterNumber,
            Content = request.Content,
            CreatedAt = DateTime.UtcNow
        };

        _context.Notes.Add(note);
        await _context.SaveChangesAsync();

        return new NoteDto(
            note.Id,
            note.BookId,
            book.Title,
            note.ChapterNumber,
            note.Content,
            note.CreatedAt,
            note.UpdatedAt
        );
    }

    public async Task<NoteDto?> UpdateNoteAsync(int noteId, int userId, UpdateNoteRequest request)
    {
        var note = await _context.Notes
            .Include(n => n.Book)
            .FirstOrDefaultAsync(n => n.Id == noteId && n.UserId == userId);

        if (note == null) return null;

        note.Content = request.Content;
        note.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        return new NoteDto(
            note.Id,
            note.BookId,
            note.Book!.Title,
            note.ChapterNumber,
            note.Content,
            note.CreatedAt,
            note.UpdatedAt
        );
    }

    public async Task<bool> DeleteNoteAsync(int noteId, int userId)
    {
        var note = await _context.Notes
            .FirstOrDefaultAsync(n => n.Id == noteId && n.UserId == userId);

        if (note == null) return false;

        _context.Notes.Remove(note);
        await _context.SaveChangesAsync();
        return true;
    }
}
