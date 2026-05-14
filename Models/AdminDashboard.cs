using System.Globalization;

namespace ZenRead.Models;

public class AdminDashboardViewModel
{
    public DashboardStats Stats { get; set; } = new();
    public List<BookRow> Books { get; set; } = new();
    public List<Notification> Notifications { get; set; } = new();
    public List<RecentActivity> RecentActivities { get; set; } = new();
}

public class DashboardStats
{
    public int TotalBooks { get; set; }
    public int TotalUsers { get; set; }
    public decimal AvgRating { get; set; }
    public int MonthlyReads { get; set; }
    public decimal GrowthPercent { get; set; }
    public decimal CompletionRate { get; set; }

    // Format helpers — always 2 decimal places
    public string AvgRatingFormatted => AvgRating.ToString("F2", CultureInfo.InvariantCulture);
    public string GrowthPercentFormatted => GrowthPercent.ToString("F2", CultureInfo.InvariantCulture);
    public string CompletionRateFormatted => CompletionRate.ToString("F2", CultureInfo.InvariantCulture);
}

public class BookRow
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Author { get; set; } = string.Empty;
    public decimal Rating { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime DateAdded { get; set; }
    public int Views { get; set; }

    // Format helpers
    public string RatingFormatted => Rating.ToString("F2", CultureInfo.InvariantCulture);
    public string StatusCssClass => Status.ToLowerInvariant();
}

public class Notification
{
    public string Message { get; set; } = string.Empty;
    public string Type { get; set; } = "info"; // info, success, warning, error
    public DateTime Timestamp { get; set; } = DateTime.Now;
    public bool IsRead { get; set; }
}

public class RecentActivity
{
    public string Action { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
}
