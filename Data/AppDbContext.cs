using Microsoft.EntityFrameworkCore;
using ZenRead.Entities;

namespace ZenRead.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<Book> Books => Set<Book>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Chapter> Chapters => Set<Chapter>();
    public DbSet<Bookmark> Bookmarks => Set<Bookmark>();
    public DbSet<Note> Notes => Set<Note>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // User configuration
        modelBuilder.Entity<User>(entity =>
        {
            entity.HasIndex(u => u.Email).IsUnique();
            entity.Property(u => u.Role).HasDefaultValue("User");
        });

        // Book configuration
        modelBuilder.Entity<Book>(entity =>
        {
            entity.HasIndex(b => b.Category);
            entity.HasIndex(b => b.IsFeatured);
            entity.Property(b => b.Rating).HasPrecision(4, 2);
            entity.Property(b => b.AiFullSummary).HasColumnType("nvarchar(max)");
            entity.Property(b => b.AiMainCharactersJson).HasColumnType("nvarchar(max)");
            entity.Property(b => b.AiHighlightsJson).HasColumnType("nvarchar(max)");
        });

        modelBuilder.Entity<Category>(entity =>
        {
            entity.HasIndex(category => category.CategoryName).IsUnique();
        });

        // Chapter configuration
        modelBuilder.Entity<Chapter>(entity =>
        {
            entity.HasOne(c => c.Book)
                  .WithMany(b => b.Chapters)
                  .HasForeignKey(c => c.BookId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(c => new { c.BookId, c.Number }).IsUnique();
        });

        // Bookmark configuration
        modelBuilder.Entity<Bookmark>(entity =>
        {
            entity.HasOne(bm => bm.User)
                  .WithMany(u => u.Bookmarks)
                  .HasForeignKey(bm => bm.UserId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(bm => bm.Book)
                  .WithMany(b => b.Bookmarks)
                  .HasForeignKey(bm => bm.BookId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(bm => new { bm.UserId, bm.BookId }).IsUnique();
        });

        // Note configuration
        modelBuilder.Entity<Note>(entity =>
        {
            entity.HasOne(n => n.User)
                  .WithMany(u => u.Notes)
                  .HasForeignKey(n => n.UserId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(n => n.Book)
                  .WithMany(b => b.Notes)
                  .HasForeignKey(n => n.BookId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // RefreshToken configuration
        modelBuilder.Entity<RefreshToken>(entity =>
        {
            entity.HasOne(rt => rt.User)
                  .WithMany(u => u.RefreshTokens)
                  .HasForeignKey(rt => rt.UserId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(rt => rt.Token).IsUnique();
        });
    }
}
