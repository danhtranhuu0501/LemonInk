namespace ZenRead.Models;

public class LibraryViewModel
{
    public string Greeting { get; set; } = string.Empty;
    public List<BookCard> FeaturedBooks { get; set; } = new();
    public List<BookCard> RecentBooks { get; set; } = new();
    public List<string> Categories { get; set; } = new();
    public List<BookmarkItem> ContinueReadingBookmarks { get; set; } = new();
}

public class LibraryPageViewModel
{
    public List<BookCard> Books { get; set; } = new();
    public List<string> Categories { get; set; } = new();
}

public class BookCard
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Author { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public decimal Rating { get; set; }
    public int ReadingTimeMinutes { get; set; }
    public string CoverGradient { get; set; } = string.Empty;
    public string CoverSvg { get; set; } = string.Empty;
}
