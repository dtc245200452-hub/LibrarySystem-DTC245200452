# KỊCH BẢN DEMO 10 PHÚT & CẨM NANG VẤN ĐÁP — ĐỀ TÀI 20 (ICTU)

- **Sinh viên:** Nguyễn Tuấn Đạt — MSSV: `DTC245200452` — Lớp: `CNTT K23C`
- **Giảng viên hướng dẫn:** TS. Dương Thu Mây

---

## PHẦN 1. KỊCH BẢN TRÌNH DIỄN TRỰC TIẾP (10 PHÚT)

1. **Phút 0–2 — Khởi động & Quan sát Hạ tầng Container:**
   - Chạy `powershell -ExecutionPolicy Bypass -File scripts\start-and-check.ps1` (hoặc `docker compose ps`).
   - Mở `http://localhost:5000/healthz` chỉ rõ 3 thành phần `PostgreSQL`, `RabbitMQ`, `OutboxBacklog` đều `Healthy`.
   - Mở `http://localhost:5001/SystemMonitor` giới thiệu Dashboard giám sát trực quan.
2. **Phút 2–4 — Demo Luồng chính & Realtime trên Web Client (`http://localhost:5001`):**
   - Tìm sách, bấm **Chi tiết** (chứng minh gọi `GET /books/{id}`).
   - Bấm **Đặt Mượn** với hồ sơ `Nguyễn Tuấn Đạt (DTC245200452)` -> chuyển sang `/Reservations` thấy trạng thái tự nhảy `Pending -> Reserved` bằng **SignalR** kèm Toast thông báo không cần F5; chỉ mã `X-Correlation-Id`.
   - Bật chế độ **Thủ thư (Auth)** -> bấm **Giao Sách** (`Borrowed`) -> **Nhận Trả** (`Returned`) -> kiểm tra kho sách tăng lại nguyên vẹn và dòng sự kiện xuất hiện trên `/SystemMonitor` (`AuditLogs`).
3. **Phút 4–8 — Chạy Trực tiếp Các Thí nghiệm Hệ thống Phân tán:**
   - Chạy `scripts\test-resilience.ps1` (`TN2`): Tắt `reservation-worker`, gửi 3 đơn -> chỉ `Ready = 3` trên RabbitMQ -> bật lại Worker -> xử lý sạch 3/3 đơn.
   - Chạy `scripts\test-broker-outage.ps1` (`TN4`): Tắt `rabbitmq` -> `/healthz` báo `503` -> API vẫn nhận `202 Accepted` lưu vào `OutboxMessages` -> bật lại `rabbitmq` -> `OutboxRelayService` tự đẩy bù thành `Reserved`.
   - Chạy `scripts\test-dlq-retry.ps1` (`TN3`): Bơm Poison Message -> cô lập vào `book-reservations.dlq`, không làm tắc đơn hợp lệ tiếp theo.
   - Chạy `scripts\test-race-condition.ps1`: 5 độc giả ICTU bắn song song vào *The Pragmatic Programmer* (`1/1` bản) -> đúng 1 `Reserved`, 4 `Rejected`, kho `0/1` không âm.
4. **Phút 8–10 — Kiểm thử tự động & Mã nguồn:**
   - Chạy `dotnet test LibrarySystem.sln -c Release` (`9/9 Passed`).
   - Mở Swagger (`http://localhost:5000/swagger`) minh họa nút Authorize (`JWT` & `X-Api-Key`).

---

## PHẦN 2. 12 CÂU HỎI VẤN ĐÁP TRỌNG TÂM & CÂU TRẢ LỜI MẪU

1. **Vì sao không trừ kho trực tiếp trong `POST /reservations` mà phải đẩy qua RabbitMQ?**
   - Để tách rời (decoupling) và điều tiết tải (traffic shaping). Khi hàng trăm độc giả cùng đặt sách đầu kỳ, API vẫn phản hồi `202 Accepted` cực nhanh không bị khóa dòng CSDL kéo dài; RabbitMQ làm bộ đệm và Worker xử lý tuần tự với `PrefetchCount = 1`.
2. **Phân biệt `Ready` và `Unacked` trong RabbitMQ?**
   - `Ready` là thông điệp đang chờ trong queue chưa giao cho consumer nào (tăng lên khi Worker dừng trong `TN2`). `Unacked` là thông điệp đã giao cho Worker nhưng chưa nhận `BasicAckAsync`; nếu Worker sập giữa chừng, RabbitMQ tự trả `Unacked` về lại `Ready` để giao lại.
3. **Tại sao phải dùng `autoAck: false` (Manual ACK)?**
   - Nếu bật `autoAck: true`, RabbitMQ xóa ngay thông điệp lúc vừa gửi đi; nếu Worker crash trước khi ghi PostgreSQL thì đơn hàng sẽ mất vĩnh viễn. Với `autoAck: false`, Worker chỉ gửi `BasicAckAsync` **sau khi DB Transaction đã `CommitAsync` thành công**.
4. **Nếu Worker sập sau khi đã `CommitAsync` nhưng chưa kịp gửi `BasicAckAsync` thì sao?**
   - RabbitMQ sẽ giao lại thông điệp đó (at-least-once delivery). Lúc này chốt chặn **Idempotent Consumer** (`ProcessedMessages` có khóa chính `(MessageId, ConsumerName)` nằm trong cùng DB Transaction) sẽ phát hiện `MessageId` đã xử lý, bỏ qua không trừ kho lần thứ 2 và gửi `ACK`.
5. **Giải thích cách chống Over-booking khi 5 người đặt cùng lúc 1 cuốn sách duy nhất?**
   - Worker thực thi câu lệnh Atomic SQL `UPDATE "Books" SET "AvailableCopies" = "AvailableCopies" - 1 WHERE "Id" = @bookId AND "AvailableCopies" > 0` kết hợp ràng buộc `CHECK ("AvailableCopies" >= 0)` của PostgreSQL. Mức khóa dòng (row-level lock) của PostgreSQL bảo đảm chỉ đúng 1 câu lệnh trả về `rowsAffected = 1` (`Reserved`), 4 lệnh còn lại trả `0` (`Rejected`).
6. **Vì sao cần Transactional Outbox trong `POST /reservations`?**
   - Để giải quyết bài toán Dual-Write. Nếu lưu PostgreSQL xong mới gọi RabbitMQ trực tiếp, khi RabbitMQ tạm tắt (`TN4`) sẽ sinh đơn `Pending` mồ côi vĩnh viễn trong DB. Với Outbox, `Reservation` và `OutboxMessage` được ghi trong cùng 1 Transaction; khi Broker sống lại, `OutboxRelayService` tự động đẩy bù không mất dữ liệu.
7. **Hệ thống xử lý lỗi tạm thời và Poison Message khác nhau thế nào?**
   - Poison Message (JSON hỏng / thiếu ID) được `BasicNackAsync(requeue: false)` chuyển thẳng sang `book-reservations.dlq` để tránh vòng lặp vô hạn. Lỗi hạ tầng tạm thời được thử lại có giới hạn tối đa `3` lần theo Exponential Backoff (`1s -> 2s -> 4s`) qua header `x-retry-count`; hết 3 lần mới đẩy sang DLQ.
8. **Vai trò của Topic Exchange `library.events` và wildcard `reservation.*`?**
   - Cho phép 1 sự kiện miền sau khi thay đổi trạng thái được fan-out song song tới nhiều subscriber độc lập mà bên phát không cần biết ai đang lắng nghe: `library.events.audit` (ghi bảng `AuditLogs`) và `library.events.realtime` (đẩy SignalR tới Web Client). Ký tự `*` khớp đúng 1 từ sau dấu chấm, còn `#` khớp 0 hoặc nhiều từ.
9. **Vì sao trong `docker-compose.yml`, WebClient dùng `http://library-api:8080` còn trình duyệt lại kết nối SignalR tới `http://localhost:5000`?**
   - Bên trong Docker network `library-network`, container `web-client` phân giải DNS nội bộ theo service name `library-api` và cổng nội bộ `8080` (`localhost` bên trong container chỉ trỏ về chính container đó). Ngược lại, mã JavaScript SignalR chạy trên trình duyệt của máy host nên phải gọi qua cổng ánh xạ ra host là `localhost:5000` (`PublicApiBaseUrl`).
10. **Tại sao container trạng thái `Up` chưa đủ chứng minh dịch vụ khỏe mạnh?**
    - Tiến trình container có thể vẫn sống (`Up`) nhưng mất kết nối tới PostgreSQL hoặc RabbitMQ. Vì vậy phải cấu hình `healthcheck` gọi `/healthz` kiểm tra thực chất cả DB, RabbitMQ và Outbox backlog (trả `503` khi mất Broker như trong `TN4`).
11. **Phân tích hệ thống dưới góc nhìn định lý CAP?**
    - Khi xảy ra phân mảnh mạng (Partition — ví dụ mất kết nối tới RabbitMQ ở `TN4`), hệ thống cân bằng theo từng lát cắt: tồn kho sách ở PostgreSQL ưu tiên **Strong Consistency (CP)** để không bao giờ âm kho, còn việc tiếp nhận đơn (`Outbox`) và cập nhật Audit/Realtime chấp nhận **Eventual Consistency (AP)** để tối đa tính sẵn sàng.
12. **Vì sao 5 API tối thiểu giữ truy cập mở còn API Thủ thư dùng JWT + `X-Api-Key`?**
    - Giữ 5 API cốt lõi mở giúp quá trình tra cứu và kiểm thử tự động theo đặc tả đề bài thuận tiện; trong khi các hành động thay đổi nghiệp vụ nhạy cảm (`borrow`, `return`, `POST /books`, `audit-logs`, `stats`) được bảo vệ chặt bằng Role `Librarian` (chấp nhận cả JWT Bearer lẫn `X-Api-Key`).
