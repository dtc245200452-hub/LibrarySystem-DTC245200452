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

---

## Phase 4 — Kiểm thử Tự động (`xUnit`), 6 Script PowerShell & Kiểm chứng Thực nghiệm trên Docker

- **Trạng thái:** Hoàn thành 100% — Toàn bộ test tự động và 5 kịch bản thực nghiệm trên 5 container Docker đều PASS.
- **Kết quả kiểm thử thực tế:**
  1. **`dotnet test LibrarySystem.sln -c Release`:** `Passed! - Failed: 0, Passed: 9, Skipped: 0, Total: 9` (bao phủ Atomic Decrement, Idempotency `ProcessedMessages`, Out-of-Stock, Duplicate Book, Max 5 Books, Public Core APIs, String Enum JSON + Outbox, Composite Auth 401/JWT/ApiKey, State Machine Borrow/Return).
  2. **Khởi chạy 5 container (`scripts\start-and-check.ps1`):** Tự động phát hiện `edusubmit-rabbitmq` đang chiếm cổng `5672`/`15672` (không can thiệp `edusubmit-rabbitmq`), ánh xạ `library-rabbitmq` sang `5673`/`15673` trong `.env`. Cả 5 container (`library-postgres`, `library-rabbitmq`, `library-api`, `library-reservation-worker`, `library-web-client`) đều `Up / Healthy`. Tất cả 5 trang WebClient trả `HTTP 200`.
  3. **`TN1` (`scripts\test-system.ps1`):** PASS — `/healthz` `Healthy (4.6 ms)`, `POST /reservations` `202 Accepted` (`Pending`), Worker -> `Reserved` sau `1s`, chặn `401` khi thiếu Auth, giao sách bằng JWT (`Borrowed`), trả sách bằng `X-Api-Key` (`Returned`, kho `3/3`), hủy giữ chỗ (`Cancelled`, kho `3/3`), `AuditEventSubscriber` ghi đủ `5` sự kiện Audit theo `CorrelationId: tn1-952b63ab51`.
  4. **`TN2` (`scripts\test-resilience.ps1`):** PASS — Dừng `reservation-worker`, gửi 3 đơn -> RabbitMQ `Ready = 3 | Unacked = 0` -> bật lại Worker -> xử lý xong cả 3 đơn sang `Reserved` trong `3s`.
  5. **`TN3` (`scripts\test-dlq-retry.ps1`):** PASS — Bơm 1 Poison Message -> `book-reservations.dlq` tăng từ `0` lên `1`; đơn hợp lệ kế tiếp vẫn xử lý `Reserved` bình thường không bị tắc queue.
  6. **`TN4` (`scripts\test-broker-outage.ps1`):** PASS — Dừng `library-rabbitmq` -> `/healthz` trả `503` -> `POST /reservations` vẫn trả **`202 Accepted`** với `pendingOutboxMessages = 1` -> bật lại `library-rabbitmq` -> `OutboxRelayService` tự đẩy bù và Worker xử lý thành `Reserved` ở giây thứ `7`.
  7. **`Race Condition` (`scripts\test-race-condition.ps1`):** PASS — Bắn song song 5 luồng thật từ `DTC245200452..456` vào sách `The Pragmatic Programmer` (`1/1` bản) -> Đúng `1` đơn `Reserved` (`DTC245200454`), `4` đơn `Rejected`, kho `0/1` không bao giờ âm, sau đó tự động hoàn kho về `1/1`.
- **Tệp tạo mới / chỉnh sửa:**
  - `LibrarySystem.sln`, `tests/Library.Tests/{Library.Tests.csproj,ReservationProcessorTests.cs,ApiIntegrationAndAuthTests.cs}`
  - `scripts/{start-and-check.ps1,test-system.ps1,test-resilience.ps1,test-dlq-retry.ps1,test-broker-outage.ps1,test-race-condition.ps1}`, `requests.http`

---

## Phase 5 — Tài liệu `README.md`, Kịch bản Vấn đáp, Quyển Báo cáo BTL chuẩn ICTU & Chốt Git Tag `du-an-final`

- **Trạng thái:** Hoàn thành 100% — Toàn bộ tiêu chí nghiệm thu (Definition of Done) đã được kiểm chứng thực tế.
- **Sản phẩm đã bàn giao:**
  - `README.md`: Cập nhật trọn vẹn sơ đồ kiến trúc 5 container, máy trạng thái 7 trạng thái, bảng API/Auth, hướng dẫn khởi chạy & 5 kịch bản thực nghiệm.
  - `docs/Bao_Cao_BTL_De20_NguyenTuanDat_DTC245200452.docx`: Quyển Báo cáo Bài tập lớn chuẩn ICTU (A4, lề `3.5/2.0/2.0/2.0 cm`, Times New Roman `13pt`, dãn dòng `1.5`, Bìa chính có khung + Bìa phụ + logo ICTU, GVHD `TS. Dương Thu Mây`, SVTH `Nguyễn Tuấn Đạt — DTC245200452 — CNTT K23C`, `THÁI NGUYÊN, 2026`, 4 Chương đầy đủ, Mục 3.8 Minh chứng sử dụng AI Human-in-the-Loop, số liệu thực nghiệm thật từ Phase 4).
  - `docs/DEMO_AND_VIVA_GUIDE.md`: Kịch bản trình diễn 10 phút & 12 câu hỏi vấn đáp trọng tâm.
  - `DEVLOG.md`: Nhật ký phát triển + thông tin điền Sheet `Dự án`.
  - Git local: Nối tiếp chính xác lịch sử 8 commit ngày `16/11/2026` từ `origin/main` + 5 commit Phase 1–5 + tag local `du-an-final` (chưa push lên remote).
