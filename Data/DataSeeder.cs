using ZenRead.Entities;

namespace ZenRead.Data;

public static class DataSeeder
{
    public static async Task SeedAsync(AppDbContext context)
    {
        // Check if data already exists
        if (context.Books.Any())
        {
            Console.WriteLine("Database already has data. Skipping seed.");
            return;
        }

        Console.WriteLine("Seeding database with sample data...");

        // ============ SEED BOOKS ============
        var books = new List<Book>
        {
            // 1. Tư Duy Nhanh và Chậm
            new Book
            {
                Title = "Tư Duy Nhanh và Chậm",
                Author = "Daniel Kahneman",
                Category = "Tâm lý học",
                Rating = 9.50m,
                ReadingTimeMinutes = 18,
                CoverGradient = "linear-gradient(135deg, #667eea 0%, #764ba2 100%)",
                CoverSvg = "<svg viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"#fff\" stroke-width=\"1.5\" stroke-linecap=\"round\" stroke-linejoin=\"round\"><path d=\"M12 2a7 7 0 0 1 7 7c0 2.38-1.19 4.47-3 5.74V17a2 2 0 0 1-2 2h-4a2 2 0 0 1-2-2v-2.26C6.19 13.47 5 11.38 5 9a7 7 0 0 1 7-7z\"/><line x1=\"9\" y1=\"21\" x2=\"15\" y2=\"21\"/></svg>",
                Introduction = "Cuốn sách kinh điển của nhà tâm lý học đoạt giải Nobel Daniel Kahneman đưa chúng ta vào hành trình khám phá hai hệ thống tư duy chi phối mọi quyết định trong cuộc sống. Hệ Thống 1 hoạt động nhanh, tự động và dựa trên trực giác. Hệ Thống 2 chậm rãi, cân nhắc và đòi hỏi nỗ lực tinh thần.",
                IsFeatured = true,
                IsPublished = true,
                CreatedAt = DateTime.UtcNow.AddDays(-30)
            },

            // 2. Sapiens
            new Book
            {
                Title = "Sapiens: Lược Sử Loài Người",
                Author = "Yuval Noah Harari",
                Category = "Lịch sử",
                Rating = 9.25m,
                ReadingTimeMinutes = 22,
                CoverGradient = "linear-gradient(135deg, #f093fb 0%, #f5576c 100%)",
                CoverSvg = "<svg viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"#fff\" stroke-width=\"1.5\" stroke-linecap=\"round\" stroke-linejoin=\"round\"><circle cx=\"12\" cy=\"12\" r=\"10\"/><line x1=\"2\" y1=\"12\" x2=\"22\" y2=\"12\"/><path d=\"M12 2a15.3 15.3 0 0 1 4 10 15.3 15.3 0 0 1-4 10 15.3 15.3 0 0 1-4-10 15.3 15.3 0 0 1 4-10z\"/></svg>",
                Introduction = "Một hành trình qua 70,000 năm lịch sử loài người, từ thời kỳ đồ đá đến thời hiện đại. Harari phân tích cách loài người đã tiến hóa, hình thành các xã hội và tạo ra những huyền thoại chung định hình thế giới.",
                IsFeatured = true,
                IsPublished = true,
                CreatedAt = DateTime.UtcNow.AddDays(-28)
            },

            // 3. Atomic Habits
            new Book
            {
                Title = "Atomic Habits",
                Author = "James Clear",
                Category = "Tự lực",
                Rating = 9.00m,
                ReadingTimeMinutes = 15,
                CoverGradient = "linear-gradient(135deg, #4facfe 0%, #00f2fe 100%)",
                CoverSvg = "<svg viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"#fff\" stroke-width=\"1.5\" stroke-linecap=\"round\" stroke-linejoin=\"round\"><polygon points=\"13 2 3 14 12 14 11 22 21 10 12 10 13 2\"/></svg>",
                Introduction = "Cuốn sách về cách xây dựng thói quen tốt và phá bỏ thói quen xấu một cách hiệu quả. James Clear cung cấp một framework đơn giản nhưng mạnh mẽ để cải thiện mỗi ngày một chút.",
                IsFeatured = true,
                IsPublished = true,
                CreatedAt = DateTime.UtcNow.AddDays(-25)
            },

            // 4. Đắc Nhân Tâm
            new Book
            {
                Title = "Đắc Nhân Tâm",
                Author = "Dale Carnegie",
                Category = "Tự lực",
                Rating = 8.75m,
                ReadingTimeMinutes = 14,
                CoverGradient = "linear-gradient(135deg, #43e97b 0%, #38f9d7 100%)",
                CoverSvg = "<svg viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"#fff\" stroke-width=\"1.5\" stroke-linecap=\"round\" stroke-linejoin=\"round\"><path d=\"M17 21v-2a4 4 0 0 0-4-4H5a4 4 0 0 0-4 4v2\"/><circle cx=\"9\" cy=\"7\" r=\"4\"/><path d=\"M23 21v-2a4 4 0 0 0-3-3.87\"/><path d=\"M16 3.13a4 4 0 0 1 0 7.75\"/></svg>",
                Introduction = "Cuốn sách kinh điển về nghệ thuật giao tiếp và thuyết phục. Dale Carnegie chia sẻ những nguyên tắc vàng để xây dựng mối quan hệ tốt đẹp và ảnh hưởng đến người khác một cách tích cực.",
                IsFeatured = false,
                IsPublished = true,
                CreatedAt = DateTime.UtcNow.AddDays(-22)
            },

            // 5. Nghĩ Giàu Làm Giàu
            new Book
            {
                Title = "Nghĩ Giàu Làm Giàu",
                Author = "Napoleon Hill",
                Category = "Kinh doanh",
                Rating = 7.50m,
                ReadingTimeMinutes = 16,
                CoverGradient = "linear-gradient(135deg, #fa709a 0%, #fee140 100%)",
                CoverSvg = "<svg viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"#fff\" stroke-width=\"1.5\" stroke-linecap=\"round\" stroke-linejoin=\"round\"><path d=\"M12 1L1 7l11 6 11-6-11-6z\"/><path d=\"M1 13l11 6 11-6\"/><path d=\"M1 19l11 6 11-6\"/></svg>",
                Introduction = "Một trong những cuốn sách tự lực kinh doanh bán chạy nhất mọi thời đại. Napoleon Hill nghiên cứu hàng trăm triệu phú và chia sẻ các nguyên tắc thành công vĩnh cửu.",
                IsFeatured = false,
                IsPublished = true,
                CreatedAt = DateTime.UtcNow.AddDays(-20)
            },

            // 6. Ikigai
            new Book
            {
                Title = "Ikigai",
                Author = "Héctor García",
                Category = "Triết học",
                Rating = 8.50m,
                ReadingTimeMinutes = 12,
                CoverGradient = "linear-gradient(135deg, #a18cd1 0%, #fbc2eb 100%)",
                CoverSvg = "<svg viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"#fff\" stroke-width=\"1.5\" stroke-linecap=\"round\" stroke-linejoin=\"round\"><circle cx=\"12\" cy=\"12\" r=\"10\"/><path d=\"M8 14s1.5 2 4 2 4-2 4-2\"/><line x1=\"9\" y1=\"9\" x2=\"9.01\" y2=\"9\"/><line x1=\"15\" y1=\"9\" x2=\"15.01\" y2=\"9\"/></svg>",
                Introduction = "Khám phá bí quyết sống lâu và hạnh phúc từ những cụ già Okinawa, Nhật Bản. Ikigai là lý tưởng giúp bạn tìm ra mục đích sống và cân bằng cuộc đời.",
                IsFeatured = false,
                IsPublished = true,
                CreatedAt = DateTime.UtcNow.AddDays(-18)
            },

            // 7. Deep Work
            new Book
            {
                Title = "Deep Work",
                Author = "Cal Newport",
                Category = "Kinh doanh",
                Rating = 9.10m,
                ReadingTimeMinutes = 17,
                CoverGradient = "linear-gradient(135deg, #ffecd2 0%, #fcb69f 100%)",
                CoverSvg = "<svg viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"#fff\" stroke-width=\"1.5\" stroke-linecap=\"round\" stroke-linejoin=\"round\"><circle cx=\"12\" cy=\"12\" r=\"10\"/><circle cx=\"12\" cy=\"12\" r=\"6\"/><circle cx=\"12\" cy=\"12\" r=\"2\"/></svg>",
                Introduction = "Cuốn sách về nghệ thuật làm việc sâu - tập trung không bị phân tâm vào những công việc đòi hỏi kỹ năng cao. Cal Newport chỉ ra cách thành công trong thời đại kỹ thuật số.",
                IsFeatured = true,
                IsPublished = true,
                CreatedAt = DateTime.UtcNow.AddDays(-15)
            },

            // 8. Homo Deus
            new Book
            {
                Title = "Homo Deus",
                Author = "Yuval Noah Harari",
                Category = "Khoa học",
                Rating = 8.90m,
                ReadingTimeMinutes = 20,
                CoverGradient = "linear-gradient(135deg, #a1c4fd 0%, #c2e9fb 100%)",
                CoverSvg = "<svg viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"#fff\" stroke-width=\"1.5\" stroke-linecap=\"round\" stroke-linejoin=\"round\"><path d=\"M4.5 16.5c-1.5 1.26-2 5-2 5s3.74-.5 5-2c.71-.84.7-2.13-.09-2.91a2.18 2.18 0 0 0-2.91-.09z\"/><path d=\"M12 15l-3-3a22 22 0 0 1 2-3.95A12.88 12.88 0 0 1 22 2c0 2.72-.78 7.5-6 11a22.35 22.35 0 0 1-4 2z\"/></svg>",
                Introduction = "Phần tiếp theo của Sapiens, Harari nhìn về tương lai của loài người và những thách thức lớn nhất mà chúng ta sẽ đối mặt: trí tuệ nhân tạo, quyền lực của thuật toán và việc tạo ra các 'thần linh'.",
                IsFeatured = false,
                IsPublished = true,
                CreatedAt = DateTime.UtcNow.AddDays(-12)
            },

            // 9. Người Giàu Có Nhất Thành Babylon
            new Book
            {
                Title = "Người Giàu Có Nhất Thành Babylon",
                Author = "George S. Clason",
                Category = "Kinh doanh",
                Rating = 8.20m,
                ReadingTimeMinutes = 11,
                CoverGradient = "linear-gradient(135deg, #d4fc79 0%, #96e6a1 100%)",
                CoverSvg = "<svg viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"#fff\" stroke-width=\"1.5\" stroke-linecap=\"round\" stroke-linejoin=\"round\"><line x1=\"12\" y1=\"1\" x2=\"12\" y2=\"23\"/><path d=\"M17 5H9.5a3.5 3.5 0 0 0 0 7h5a3.5 3.5 0 0 1 0 7H6\"/></svg>",
                Introduction = "Những nguyên tắc tài chính cổ xưa từ Babylon được kể lại qua những câu chuyện hấp dẫn, dạy cho chúng ta cách quản lý tiền bạc và xây dựng sự giàu có.",
                IsFeatured = false,
                IsPublished = true,
                CreatedAt = DateTime.UtcNow.AddDays(-10)
            },

            // 10. Outliers
            new Book
            {
                Title = "Outliers",
                Author = "Malcolm Gladwell",
                Category = "Tâm lý học",
                Rating = 8.60m,
                ReadingTimeMinutes = 16,
                CoverGradient = "linear-gradient(135deg, #ff9a9e 0%, #fecfef 100%)",
                CoverSvg = "<svg viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"#fff\" stroke-width=\"1.5\" stroke-linecap=\"round\" stroke-linejoin=\"round\"><line x1=\"18\" y1=\"20\" x2=\"18\" y2=\"10\"/><line x1=\"12\" y1=\"20\" x2=\"12\" y2=\"4\"/><line x1=\"6\" y1=\"20\" x2=\"6\" y2=\"14\"/></svg>",
                Introduction = "Malcolm Gladwell khám phá những yếu tố bí ẩn đằng sau sự thành công vượt trội. Ông chỉ ra rằng thành công không chỉ do tài năng cá nhân mà còn phụ thuộc vào cơ hội, văn hóa và 10,000 giờ luyện tập.",
                IsFeatured = false,
                IsPublished = true,
                CreatedAt = DateTime.UtcNow.AddDays(-8)
            },

            // 11. Bước Chậm Lại Giữa Thế Gian Vội Vã
            new Book
            {
                Title = "Bước Chậm Lại Giữa Thế Gian Vội Vã",
                Author = "Hae Min",
                Category = "Triết học",
                Rating = 8.30m,
                ReadingTimeMinutes = 10,
                CoverGradient = "linear-gradient(135deg, #89f7fe 0%, #66a6ff 100%)",
                CoverSvg = "<svg viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"#fff\" stroke-width=\"1.5\" stroke-linecap=\"round\" stroke-linejoin=\"round\"><path d=\"M17 8C8 10 5.9 16.17 3.82 21.34l1.89.66.95-2.3c.48.17.98.3 1.34.3C19 20 22 3 22 3c-1 2-8 2.25-13 3.25S2 11.5 2 13.5s1.75 3.75 1.75 3.75\"/></svg>",
                Introduction = "Một cuốn sách nhắc nhở chúng ta về giá trị của sự chậm rãi và tỉnh thức trong cuộc sống hiện đại đầy bận rộn. Hãy dành thời gian để hít thở, quan sát và trân trọng từng khoảnh khắc.",
                IsFeatured = false,
                IsPublished = true,
                CreatedAt = DateTime.UtcNow.AddDays(-5)
            },

            // 12. The Psychology of Money
            new Book
            {
                Title = "The Psychology of Money",
                Author = "Morgan Housel",
                Category = "Kinh doanh",
                Rating = 9.20m,
                ReadingTimeMinutes = 14,
                CoverGradient = "linear-gradient(135deg, #fddb92 0%, #d1fdff 100%)",
                CoverSvg = "<svg viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"#fff\" stroke-width=\"1.5\" stroke-linecap=\"round\" stroke-linejoin=\"round\"><line x1=\"12\" y1=\"1\" x2=\"12\" y2=\"23\"/><path d=\"M17 5H9.5a3.5 3.5 0 0 0 0 7h5a3.5 3.5 0 0 1 0 7H6\"/></svg>",
                Introduction = "Morgan Housel chia sẻ những bài học quý giá về tiền bạc thông qua các câu chuyện thực tế. Ông chỉ ra rằng cách chúng ta nghĩ về tiền quan trọng hơn kiến thức tài chính.",
                IsFeatured = true,
                IsPublished = true,
                CreatedAt = DateTime.UtcNow.AddDays(-2)
            }
        };

        var categories = books
            .Select(book => book.Category.Trim())
            .Where(categoryName => !string.IsNullOrWhiteSpace(categoryName))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(categoryName => new Category
            {
                CategoryName = categoryName,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            })
            .ToList();

        if (categories.Count > 0)
        {
            context.Categories.AddRange(categories);
            await context.SaveChangesAsync();
        }

        context.Books.AddRange(books);
        await context.SaveChangesAsync();

        // ============ SEED CHAPTERS ============
        var thinkingBook = books[0]; // Tư Duy Nhanh và Chậm
        var chapters = new List<Chapter>
        {
            new Chapter
            {
                BookId = thinkingBook.Id,
                Number = 1,
                Title = "Hai Hệ Thống Tư Duy",
                ReadingTimeMinutes = 6,
                Content = @"<p>Kahneman mở đầu bằng một thí nghiệm đơn giản: hãy nhìn bức ảnh một người phụ nữ đang tức giận. Bạn ngay lập tức nhận ra cảm xúc đó mà không cần suy nghĩ — đó chính là <strong>Hệ Thống 1</strong> đang hoạt động.</p>

<p>Hệ Thống 1 là chế độ tư duy tự động, nhanh như chớp. Nó giúp bạn lái xe trên con đường quen thuộc, đọc hiểu biểu cảm khuôn mặt, hoặc phản xạ tránh vật cản. Nó hoạt động không ngừng nghỉ và tiêu tốn rất ít năng lượng tinh thần.</p>

<blockquote>""Một đặc điểm đáng chú ý của đời sống tinh thần là bạn hiếm khi bị bí. Bạn luôn có ấn tượng, trực giác, cảm xúc và ý kiến ngay lập tức về hầu hết mọi thứ xảy ra xung quanh.""</blockquote>

<p>Ngược lại, <strong>Hệ Thống 2</strong> là chế độ tư duy chậm, có chủ đích. Bạn kích hoạt nó khi giải một bài toán phức tạp, so sánh hai sản phẩm trước khi mua, hoặc lập kế hoạch cho một dự án. Nó đòi hỏi sự tập trung cao độ và tiêu hao nhiều năng lượng.</p>

<p>Điểm mấu chốt là: Hệ Thống 2 ""lười biếng"". Nó thường chấp nhận những gợi ý của Hệ Thống 1 mà không kiểm tra lại. Đây chính là nguồn gốc của phần lớn các sai lầm trong tư duy của chúng ta.</p>"
            },
            new Chapter
            {
                BookId = thinkingBook.Id,
                Number = 2,
                Title = "Thiên Kiến Nhận Thức và Hiệu Ứng Neo",
                ReadingTimeMinutes = 7,
                Content = @"<p>Kahneman và đồng nghiệp Amos Tversky đã dành hàng thập kỷ nghiên cứu các <strong>thiên kiến nhận thức</strong> (cognitive biases) — những lỗi tư duy có hệ thống mà não bộ con người mắc phải một cách tự nhiên.</p>

<p>Một trong những thiên kiến nổi bật nhất là <strong>Hiệu ứng Neo</strong> (Anchoring Effect). Trong một thí nghiệm kinh điển, Kahneman hỏi người tham gia: ""Tỷ lệ các quốc gia châu Phi trong Liên Hợp Quốc cao hơn hay thấp hơn 65%?"" rồi yêu cầu họ đoán con số chính xác. Nhóm được ""neo"" ở 65% đưa ra ước đoán trung bình là 45%. Nhóm khác được neo ở 10% chỉ đoán trung bình 25%.</p>

<blockquote>""Con số neo không cần phải có ý nghĩa. Trong một thí nghiệm, chúng tôi dùng bánh xe may mắn — và nó vẫn ảnh hưởng mạnh mẽ đến câu trả lời của mọi người.""</blockquote>

<p><strong>Thiên kiến Có sẵn</strong> (Availability Bias) là một lỗi tư duy khác: chúng ta đánh giá xác suất của sự kiện dựa trên mức độ dễ dàng nhớ lại ví dụ. Sau khi xem tin tức về tai nạn máy bay, mọi người đều đánh giá quá cao rủi ro bay — dù thống kê cho thấy đi máy bay an toàn hơn lái xe gấp nhiều lần.</p>"
            },
            new Chapter
            {
                BookId = thinkingBook.Id,
                Number = 3,
                Title = "Sự Tự Tin Thái Quá và Nghệ Thuật Ra Quyết Định",
                ReadingTimeMinutes = 5,
                Content = @"<p>Chương cuối, Kahneman đặt câu hỏi: nếu tư duy của chúng ta có nhiều lỗi đến vậy, làm sao để ra quyết định tốt hơn?</p>

<p><strong>Sự tự tin thái quá</strong> (Overconfidence) là thiên kiến nguy hiểm nhất trong kinh doanh và đầu tư. Kahneman chỉ ra rằng các chuyên gia tài chính dự đoán thị trường không chính xác hơn... tung đồng xu. Nhưng họ luôn tự tin rằng mình đúng.</p>

<blockquote>""Ảo tưởng về kỹ năng được duy trì bởi một nền văn hóa chuyên nghiệp hùng mạnh. Chúng ta biết rằng mọi người có thể duy trì niềm tin phi lý khi nền văn hóa hỗ trợ niềm tin đó.""</blockquote>

<p>Kahneman đề xuất khái niệm <strong>""Pre-mortem""</strong> — trước khi bắt đầu dự án, hãy tưởng tượng nó đã thất bại và viết ra lý do tại sao. Kỹ thuật này kích hoạt Hệ Thống 2 và giúp nhóm nhìn ra rủi ro mà sự lạc quan tập thể đã che khuất.</p>

<p>Bài học lớn nhất: <em>đừng tin vào trực giác một cách mù quáng, nhưng cũng đừng phủ nhận nó hoàn toàn</em>. Hãy học cách nhận biết khi nào trực giác đáng tin và khi nào cần kích hoạt tư duy chậm để phân tích kỹ lưỡng.</p>"
            }
        };

        context.Chapters.AddRange(chapters);
        await context.SaveChangesAsync();

        // ============ SEED ADMIN USER ============
        var adminUser = new User
        {
            Email = "admin@lemonink.app",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Admin123!"),
            FullName = "LemonInk Admin",
            Role = "Admin",
            AuthProvider = "system",
            CreatedAt = DateTime.UtcNow
        };

        context.Users.Add(adminUser);
        await context.SaveChangesAsync();

        Console.WriteLine($"Database seeded successfully!");
        Console.WriteLine($"- {categories.Count} categories added");
        Console.WriteLine($"- {books.Count} books added");
        Console.WriteLine($"- {chapters.Count} chapters added");
        Console.WriteLine($"- 1 admin user created (admin@lemonink.app / Admin123!)");
    }
}
