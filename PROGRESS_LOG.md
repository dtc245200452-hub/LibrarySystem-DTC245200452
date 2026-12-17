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

---

## Phase 2 — Lõi Hệ thống Phân tán: Outbox, Auth (`JWT` + `X-Api-Key`), Worker Atomic Tx, Retry/DLQ, Sweeper, Pub/Sub & SignalR

- **Trạng thái:** Hoàn thành (`dotnet build LibrarySystem.sln -c Release`: `Build succeeded. 0 Error(s)`).
- **Ánh xạ yêu cầu đã đóng:**
  - `BUG-03`: Triển khai **Transactional Outbox** trong `POST /reservations` (`Reservation` + `OutboxMessage` commit trong cùng DB Transaction) + `OutboxRelayService` & `OutboxSignal` + `OutboxHealthCheck`.
  - `BUG-05` & `MR-01` & `MR-02`: Tách `ReservationProcessor` bọc toàn bộ kiểm tra `ProcessedMessages` (Idempotency) + luật chặn đặt trùng đầu sách + giới hạn `5` cuốn/người + Atomic SQL trừ kho + cập nhật trạng thái & `ExpiresAt` trong cùng 1 DB Transaction; `ReservationConsumer` triển khai **Bounded Retry 3 lần (Exponential Backoff 1s -> 2s -> 4s)** trước khi định tuyến sang DLQ (`book-reservations.dlq`), Poison Message đẩy thẳng DLQ.
  - `BUG-06`: Sửa triệt để Lost Update tại `PUT /reservations/{id}/return` và `PUT /reservations/{id}/cancel` bằng Atomic SQL `UPDATE` có điều kiện trong DB Transaction.
  - `ADR-03`: Bổ sung `PUT /reservations/{id}/cancel` và `HoldExpirationSweeper` tự động thu hồi giữ chỗ quá hạn kèm hoàn kho nguyên tử.
  - `ADR-04` (`MR-06`): Triển khai Composite Auth Policy `"Librarian"` (`JWT Bearer` từ `POST /auth/login` + `X-Api-Key`), giữ mở 5 API bắt buộc cho Độc giả, bảo vệ `borrow`, `return`, `POST /books`, `GET /audit-logs`, `GET /stats`, tích hợp nút Authorize trên Swagger.
  - `ADR-01` (`MR-07`): Triển khai Topic Exchange `library.events` fan-out đồng thời sang `AuditEventSubscriber` (`library.events.audit` -> ghi `AuditLogs`) và `RealtimeNotificationSubscriber` (`library.events.realtime` -> đẩy SignalR Hub `/hubs/reservations`).
  - `MR-05`: Cấu hình Structured Console Logging cho cả `Library.Api` và `Library.Worker`.
- **Tệp tạo mới / chỉnh sửa chính:**
  - `src/Library.Api/Auth/LibrarianAuth.cs`, `Hubs/ReservationHub.cs`, `Services/{OutboxSignal,OutboxRelayService,OutboxHealthCheck,RealtimeNotificationSubscriber}.cs`, `Endpoints/{BookEndpoints,ReservationEndpoints,SystemEndpoints}.cs`, `Program.cs`, `appsettings.json`
  - `src/Library.Worker/Services/{WorkerEventPublisher,ReservationProcessor}.cs`, `ReservationConsumer.cs`, `HoldExpirationSweeper.cs`, `AuditEventSubscriber.cs`, `Program.cs`, `appsettings.json`

---

## Phase 3 — Nâng cấp Giao diện `Library.WebClient` (Razor Pages + SignalR Realtime) & Tối ưu Docker Operations

- **Trạng thái:** Hoàn thành (`dotnet build LibrarySystem.sln -c Release`: `Build succeeded. 0 Error(s)`).
- **Ánh xạ yêu cầu đã đóng:**
  - `BUG-07` (`CN-01`, `CN-08`, `MR-03`): Nâng cấp giao diện hiện đại (`Plus Jakarta Sans` + `JetBrains Mono`), bổ sung Modal xem chi tiết sách gọi `GET /books/{id}`, nạp động thể loại & danh sách độc giả ICTU (xóa sạch dữ liệu hardcode PTIT), sửa lỗi hiển thị sai trạng thái `Pending` trên `UserReservations.cshtml`, hiển thị & copy 1 chạm `X-Correlation-Id`.
  - `ADR-06`: Tích hợp `@microsoft/signalr` cập nhật badge trạng thái, Toast thông báo và số bản khả dụng realtime không cần F5; bổ sung công tắc chuyển vai trò Độc giả / Thủ thư (`Cancel`, `Borrow`, `Return`, `AddBook`) và trang `SystemMonitor` hiển thị trực quan `/healthz`, `/stats`, `AuditLogs`.
  - `ADR-05` (`KT-09`, `KT-10`, `KT-12`): Chuyển 3 `Dockerfile` sang chạy non-root (`USER $APP_UID`), tham số hóa toàn bộ cổng host trong `docker-compose.yml` & `.env.example` để tránh xung đột với `edusubmit-rabbitmq`, bổ sung `healthcheck` thực chất bằng `bash /dev/tcp` cho `library-api` và `web-client`.
- **Tệp tạo mới / chỉnh sửa chính:**
  - `src/Library.WebClient/{Program.cs,appsettings.json,appsettings.Development.json,Dockerfile}`
  - `src/Library.WebClient/Pages/{Shared/_Layout.cshtml,Index.cshtml(.cs),Reservations.cshtml(.cs),UserReservations.cshtml(.cs),SystemMonitor.cshtml(.cs)}`
  - `src/Library.Api/Dockerfile`, `src/Library.Worker/Dockerfile`, `docker-compose.yml`, `.env.example`
