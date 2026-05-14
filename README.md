# LemonInk - Nền tảng Tóm tắt Sách Thông minh

<p align="center">
  <img src="wwwroot/images/LemonInk.png" alt="LemonInk Logo" width="200"/>
</p>

<p align="center">
  <strong>Chắt lọc tinh hoa tri thức, để mỗi lần đọc đều đi thẳng vào phần đáng nhớ nhất.</strong>
</p>

---

## Hướng dẫn cài đặt từ đầu

### Bước 1: Yêu cầu hệ thống

Đảm bảo máy đã cài đặt:
- [.NET 9.0 SDK](https://dotnet.microsoft.com/download/dotnet/9.0) trở lên
- [SQL Server](https://www.microsoft.com/sql-server/sql-server-downloads) (LocalDB, Express hoặc bản đầy đủ)
- Git (để clone project)

### Bước 2: Clone project

```bash
# Clone repository
git clone <repo-url>
cd LemonInk
```

### Bước 3: Cấu hình SQL Server

Mở file `appsettings.json` và sửa connection string phù hợp với SQL Server của bạn:

```json
"ConnectionStrings": {
  "DefaultConnection": "Server=<TÊN_SERVER>;Database=LemonInkDb;Trusted_Connection=True;TrustServerCertificate=True"
}
```


### Bước 4: Cấu hình Gemini API (Optional)

Để sử dụng tính năng AI Chat:

1. Lấy API Key tại [Google AI Studio](https://makersuite.google.com/app/apikey)
2. Thêm vào `appsettings.json`:

```json
"Gemini": {
  "ApiKey": "YOUR_API_KEY",
  "Model": "gemini-2.5-flash"
}
```

### Bước 5: Restore packages

```bash
dotnet restore
```

### Bước 6: Chạy ứng dụng

```bash
dotnet run
```

**Hoặc sử dụng Visual Studio:**
- Mở file `ZenRead.csproj`
- Nhấn `F5` để chạy

Ứng dụng sẽ khởi động tại: `https://localhost:5001` hoặc `http://localhost:5000`

> Database sẽ tự động được tạo và seed dữ liệu mẫu khi chạy lần đầu.

---

## Cấu hình nâng cao

### appsettings.json

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=.;Database=LemonInkDb;Trusted_Connection=True;TrustServerCertificate=True"
  },
  "Jwt": {
    "SecretKey": "LemonInkSecretKey2024VeryLongAndSecureKeyAtLeast32Characters!",
    "Issuer": "LemonInk",
    "Audience": "LemonInkUsers",
    "AccessTokenExpirationMinutes": 60,
    "RefreshTokenExpirationDays": 30
  },
  "Gemini": {
    "ApiKey": "YOUR_API_KEY",
    "Model": "gemini-2.5-flash"
  }
}
```

### Database Migration (Nâng cao)

Database sẽ tự động được tạo và migrate khi chạy ứng dụng lần đầu. Các lệnh dưới đây chỉ cần dùng khi cần reset hoặc thêm migration mới:

```bash
# Xem trạng thái migration hiện tại
dotnet ef migrations list

# Tạo migration mới (sau khi thay đổi model)
dotnet ef migrations add <TênMigration>

# Áp dụng tất cả migration
dotnet ef database update

# Reset database (xóa và tạo lại từ đầu)
dotnet ef database drop --force
dotnet ef database update
```

---

## Tài khoản Test

| Role | Email | Password |
|------|-------|----------|
| Admin | admin@lemonink.app | Admin123! |
| User | user@lemonink.app | User123! |

> Database sẽ tự động seed dữ liệu mẫu khi chạy lần đầu.

---

## Tính năng chính

- **Thư viện sách**: Duyệt, tìm kiếm, lọc theo thể loại
- **Đọc sách**: Giao diện tập trung, mục lục tự động, hỗ trợ tiếng Việt
- **Audio Player**: Đọc sách bằng giọng nói (Web Speech API), hỗ trợ nhiều giọng đọc, điều chỉnh tốc độ, 
- **AI Chat**: Tích hợp Google Gemini, hỏi đáp về nội dung sách
- **Bookmark & Notes**: Lưu tiến độ đọc, ghi chú cá nhân
- **Admin Panel**: Upload sách PDF, quản lý nội dung

---

## Công nghệ

| Layer | Công nghệ |
|-------|-----------|
| Backend | ASP.NET Core 9.0 |
| Database | SQL Server + EF Core 9.0 |
| Auth | JWT Bearer + BCrypt |
| AI | Google Gemini API |
| PDF | PdfPig |
| Frontend | Razor Views + Vanilla JS |

---

## Cấu trúc dự án

```
LemonInk/
├── API/Controllers/       # REST API (Auth, Books, Notes, AI)
├── Controllers/           # MVC Controllers
├── Data/                  # DbContext, Seeder
├── DTOs/                  # Data Transfer Objects
├── Entities/              # Database Models
├── Services/              # Business Logic
├── Views/                 # Razor Views
├── wwwroot/               # Static files (CSS, JS, images)
├── Program.cs             # Entry point
└── appsettings.json       # Configuration
```

---

## API Endpoints

| Endpoint | Method | Mô tả |
|----------|--------|--------|
| `/api/auth/register` | POST | Đăng ký |
| `/api/auth/login` | POST | Đăng nhập |
| `/api/auth/me` | GET | Thông tin user |
| `/api/books` | GET | Danh sách sách |
| `/api/books/{id}` | GET | Chi tiết sách |
| `/api/books/featured` | GET | Sách nổi bật |
| `/api/bookmarks` | GET/POST/DELETE | Bookmark |
| `/api/notes` | GET/POST/PUT/DELETE | Ghi chú |
| `/api/ai/summarize` | POST | Tóm tắt AI |
| `/api/ai/chat` | POST | Chat AI |

---

## Database Schema

```
User          → id, email, password, role
Book          → id, title, author, category, pdf_data, extracted_text
Chapter       → id, book_id, number, title, content
Bookmark      → id, user_id, book_id
Note          → id, user_id, book_id, chapter_id, content
RefreshToken  → id, user_id, token, expires_at
```

---

## Troubleshooting

**Lỗi kết nối SQL Server**
- Kiểm tra SQL Server đang chạy
- Sửa connection string phù hợp với server của bạn

**Lỗi Gemini API**
- Lấy API key từ [Google AI Studio](https://makersuite.google.com/app/apikey)
- Thêm vào `appsettings.json`

**Migration lỗi**
```bash
rm -rf Migrations/
dotnet ef migrations add InitialCreate
dotnet ef database update
```

---

## License

Dự án học tập và phát triển cá nhân.
