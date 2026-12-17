# PROGRESS LOG — ĐỀ TÀI 20: HỆ THỐNG THƯ VIỆN VÀ ĐẶT MƯỢN SÁCH PHÂN TÁN

> Nhật ký theo dõi tiến độ triển khai thực tế theo từng Phase bám sát `PROJECT_SPEC_AND_CONTEXT.md`.

---

## Phase 1 — Khôi phục Git, Nâng cấp `.NET 10`, Vá `BUG-01`, `BUG-02`, `BUG-04` & Nền tảng EF Core Migrations / ICTU Seed

- **Trạng thái:** Hoàn thành (Pass `dotnet build -c Release`, `0 Error(s)`).
- **Ánh xạ yêu cầu đã đóng:**
  - `ADR-02`, `ADR-05`, `ADR-07`: Khôi phục `.git` nối tiếp lịch sử 8 commit ngày `16/11/2026` từ `origin/main` (`ac5c898`); chuyển từ `EnsureCreatedAsync` sang EF Core Migrations (`InitialSchema` + `Database.MigrateAsync()`); thay thế dữ liệu seed PTIT bằng dữ liệu chuẩn ICTU (`Nguyễn Tuấn Đạt - DTC245200452` + 4 độc giả mẫu + 1 Thủ thư + 8 đầu sách CNTT).
  - `BUG-01`: Sửa lỗi biên dịch `CS1739` tại `Library.Api/Program.cs` bằng `IRabbitMqConnectionProvider` Singleton truyền async delegate cho `AspNetCore.HealthChecks.Rabbitmq 9.0.0`.
  - `BUG-02`: Cấu hình `JsonStringEnumConverter` toàn cục cho ASP.NET Core Minimal API.
  - `BUG-04`: Đồng bộ hóa `RabbitMqPublisher` bằng `SemaphoreSlim` và khai báo thống nhất toàn bộ topology (`book-reservations`, `dlx.book-reservations`, `book-reservations.dlq`, `library.events`, `library.events.audit`, `library.events.realtime`).
- **Tệp tạo mới / chỉnh sửa chính:**
  - `PROJECT_SPEC_AND_CONTEXT.md`
  - `src/Library.Data/Library.Data.csproj`, `src/Library.Api/Library.Api.csproj`, `src/Library.Worker/Library.Worker.csproj`
  - `src/Library.Contracts/Enums/ReservationStatus.cs`, `DTOs/BookDto.cs`, `DTOs/ReservationDto.cs`, `DTOs/UserDto.cs`, `DTOs/AuthDto.cs`, `DTOs/ObservabilityDto.cs`, `Events/ReservationCreatedEvent.cs`, `Events/ReservationDomainEvent.cs`, `Messaging/RabbitMqTopology.cs`
  - `src/Library.Data/Entities/{Book,User,Reservation,OutboxMessage,ProcessedMessage,AuditLog}.cs`, `LibraryDbContext.cs`, `LibraryDbContextFactory.cs`, `Migrations/*InitialSchema*`
  - `src/Library.Api/Services/{RabbitMqConnectionProvider,IRabbitMqPublisher,RabbitMqPublisher}.cs`, `Program.cs`, `Endpoints/{BookEndpoints,ReservationEndpoints}.cs`
- **Kiểm chứng thực tế:**
  - `dotnet restore LibrarySystem.sln` -> Thành công.
  - `dotnet ef migrations add InitialSchema --project src/Library.Data --startup-project src/Library.Api --output-dir Migrations` -> Thành công.
  - `dotnet build LibrarySystem.sln -c Release --no-restore` -> `Build succeeded. 0 Error(s)`.
