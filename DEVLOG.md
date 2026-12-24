# NHẬT KÝ PHÁT TRIỂN DỰ ÁN (DEVLOG) — ĐỀ TÀI 20

- **Sinh viên:** Nguyễn Tuấn Đạt (`DTC245200452` — `CNTT K23C`)
- **Repository:** `https://github.com/dtc245200452-hub/LibrarySystem-DTC245200452`
- **Thông tin điền Sheet `Dự án` khi nộp bài:**
  - **MSSV:** `dtc245200452`
  - **Link bài nộp:** `https://github.com/dtc245200452-hub/LibrarySystem-DTC245200452`
  - **Tag / commit:** `du-an-final`

---

## Tiến trình thực hiện & Các mốc Commit

1. **Mốc khởi tạo Demo ban đầu (`16/11/2026` — 8 commit từ `a7038d9` đến `ac5c898`):**
   - Khởi tạo Solution `LibrarySystem.sln` gồm 5 project (`Contracts`, `Data`, `Api`, `Worker`, `WebClient`), Docker Compose cơ bản và 3 script test sơ bộ.
2. **Mốc rà soát & thiết kế kiến trúc (`/grill-me` -> `PROJECT_SPEC_AND_CONTEXT.md`):**
   - Kiểm toán toàn bộ mã nguồn demo, phát hiện 7 lỗi nghiêm trọng (`BUG-01..BUG-07`), đối chiếu 1-1 với yêu cầu Đề 20 và chốt 8 quyết định kiến trúc (`ADR-01..ADR-08`).
3. **Phase 1 (`a0ea3e2`) — Nâng cấp `.NET 10`, Migrations & Vá lỗi nền tảng:**
   - Khôi phục `.git` nối tiếp lịch sử `origin/main`; nâng gói lên `.NET 10`; thiết kế 6 bảng 3NF + EF Core Migration `InitialSchema` + Seed Data chuẩn ICTU; vá `BUG-01` (Singleton `IRabbitMqConnectionProvider`), `BUG-02` (`JsonStringEnumConverter`), `BUG-04` (Thread-safe `RabbitMqPublisher`).
4. **Phase 2 (`3793044`) — Lõi Hệ thống Phân tán:**
   - Triển khai Transactional Outbox (`OutboxMessages`, `OutboxRelayService`) vá `BUG-03`; bọc Atomic Transaction + `ProcessedMessages` + Bounded Retry 3x + DLQ vá `BUG-05`; Atomic SQL hoàn kho vá `BUG-06`; bổ sung `HoldExpirationSweeper`, Composite Auth (`JWT` + `X-Api-Key`), Topic Exchange `library.events`, `AuditEventSubscriber` và SignalR Hub `/hubs/reservations`.
5. **Phase 3 (`9efea6b`) — Giao diện WebClient Hiện đại & Vận hành Docker:**
   - Nâng cấp Razor Pages (Modal chi tiết sách `GET /books/{id}`, nạp động độc giả/thể loại ICTU, sửa lỗi hiển thị `Pending`, cập nhật realtime bằng SignalR, trang `SystemMonitor`), chuyển 3 Dockerfile sang non-root và tham số hóa cổng trong `docker-compose.yml`.
6. **Phase 4 (`7cea0d2`) — Kiểm thử Tự động & Thực nghiệm Docker:**
   - Xây dựng `tests/Library.Tests` (`9/9 Passed`), hoàn thiện 6 script PowerShell (`start-and-check`, `TN1..TN4`, `Race Condition 5 luồng song song thật`) + `requests.http`. Toàn bộ 5 container chạy `Healthy` song song an toàn với `edusubmit-rabbitmq` và pass 100% các kịch bản thực nghiệm.
7. **Phase 5 (Tag `du-an-final`) — Tài liệu, Kịch bản Vấn đáp & Quyển Báo cáo BTL chuẩn ICTU:**
   - Hoàn thiện `README.md`, `docs/DEMO_AND_VIVA_GUIDE.md`, `DEVLOG.md`, `PROGRESS_LOG.md` và xuất Quyển Báo cáo Word `.docx` chuẩn ICTU kèm toàn bộ số liệu thực nghiệm thật.
8. **Phase 6 — Tích hợp mở rộng từ Bài 3, Bài 4 & Bài 6 đã nộp (`CNTTK23C`):**
   - Bổ sung mức ưu tiên `Priority 1–3` + RabbitMQ `x-max-priority: 3` (Bài 6 — BT1) kèm EF Core Migration `AddReservationPriority`.
   - Nâng cấp SignalR Hub phân kênh theo Group (`catalog`, `user:{userId}`, `librarians`) tách riêng `BookInventoryChanged` và `ReservationStatusChanged` (Bài 3).
   - Bổ sung endpoint `POST /graphql` với `LibraryGraphqlExecutor` tối giản (0 NuGet ngoài) + trang **GraphQL Explorer** chạy 100% offline trên `Library.WebClient` (Bài 4).
