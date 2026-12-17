# ĐẶC TẢ DỰ ÁN & NGỮ CẢNH — ĐỀ TÀI 20: HỆ THỐNG THƯ VIỆN VÀ ĐẶT MƯỢN SÁCH PHÂN TÁN

> **Vai trò tài liệu:** Đây là **Nguồn Chân Lý Duy Nhất** tổng hợp toàn bộ ngữ cảnh đầu vào (mã nguồn demo, thư mục học phần, Google Sheets, 2 Google Docs, Đề cương môn học, chuẩn ICTU), Bảng Đối chiếu Khoảng trống, 8 Quyết định Kiến trúc đã chốt qua phiên `/grill-me` (`ADR-01` .. `ADR-08`), Thiết kế Kiến trúc Đích, Đặc tả CSDL/API/Thuật toán phân tán, Kế hoạch Kiểm thử & Thí nghiệm lỗi, Đặc tả Quyển Báo cáo BTL chuẩn ICTU và Danh sách công việc theo từng Phase cho giai đoạn thực thi `/goal`.
>
> **Quy tắc bắt buộc cho phiên `/goal`:** Đọc và tuân thủ 100% mọi ràng buộc, mã yêu cầu, tên bảng/endpoint, quy tắc nghiệp vụ và tiêu chí nghiệm thu trong tài liệu này. Không tự ý lược bỏ yêu cầu bắt buộc hay thay đổi các quyết định `ADR-01..ADR-08` khi chưa có xác nhận mới từ sinh viên.

---

## MỤC 1. HỒ SƠ ĐỊNH DANH DỰ ÁN, SINH VIÊN & THANG ĐIỂM HỌC PHẦN

### 1.1. Thông tin Hành chính & Học thuật (Chuẩn in trên Bìa Báo cáo ICTU)
- **Trường:** Trường Đại học Công nghệ Thông tin và Truyền thông (ICTU)
- **Khoa:** Khoa Công nghệ thông tin
- **Ngành đào tạo:** Công nghệ thông tin — **Mã ngành:** `7480201`
- **Tên học phần:** Phát triển ứng dụng phân tán (`K23.K1.D2.2627.CNTT K23C`)
- **Giảng viên phụ trách / hướng dẫn:** `TS. Dương Thu Mây` — Khoa Công nghệ thông tin (Bộ môn Mạng và An toàn thông tin), Phó Giám đốc Trung tâm Hợp tác Doanh nghiệp, ICTU — Email: `dtmay@ictu.edu.vn`
- **Sinh viên thực hiện:** `Nguyễn Tuấn Đạt`
- **Mã sinh viên (MSSV):** `DTC245200452` (STT `11` trên Google Sheet lớp `CNTT K23C`, mã chữ thường `dtc245200452`)
- **Lớp:** `CNTT K23C`
- **Tên đề tài:** `ĐỀ TÀI 20: HỆ THỐNG THƯ VIỆN VÀ ĐẶT MƯỢN SÁCH PHÂN TÁN`
- **Địa danh & năm trên bìa báo cáo:** `THÁI NGUYÊN, 2026`
- **Kho chuẩn ICTU tham chiếu khi xuất báo cáo:** `C:\Users\dathao\Desktop\ICTU` (`Quy_Dinh_Trinh_Bay_Bao_Cao_ICTU.md`, `ictu_personnel_and_organization.json`, `generate_ictu_report.py`, `logo_ictu.png`, `Mau_Bia_Khoa_Luan_Tot_Nghiep_Khoa_CNTT.docx`).

### 1.2. Liên kết Nguồn Dữ liệu & Trạng thái trên Google Sheets
- **Thư mục môn học:** `C:\Users\dathao\Downloads\LMS-ICTU\Phát triển ứng dụng phân tán(K23.K1.D2.2627.CNTT K23C)`
- **Thư mục dự án:** `C:\Users\dathao\Downloads\LMS-ICTU\Phát triển ứng dụng phân tán(K23.K1.D2.2627.CNTT K23C)\ptudpt-de20-library-reservation-system-main`
- **Google Sheet theo dõi lớp:** `https://docs.google.com/spreadsheets/d/12MNC14G08hzxqOq4xYKxeyt_1C0Y64kh3tgY-TYY_tU/edit?gid=362376120#gid=362376120`
  - **Sheet `Danh sách SV` (dòng 16 — STT 11):** `dtc245200452` | `Nguyễn Tuấn Đạt` | `CNTT K23C` | `https://github.com/dtc245200452-hub/ptudpt-de20-library-reservation-system` | `Đề tài 20 - Hệ thống thư viện và đặt mượn sách phân tán`
  - **Sheet `Dự án` (dòng 16):** Tình trạng hiện tại `Chưa nộp` (cần điền Link bài nộp, Tag/commit, Ngày nộp sau khi hoàn tất).
  - **Lưu ý bối cảnh trùng đề trong lớp `CNTT K23C`:** Có 2 sinh viên khác cũng đăng ký Đề tài 20 là `dtc245120051` (Nguyễn Hải Đăng — STT 10) và `dtc245200587` (Ma Thị Thanh Tú — STT 48). Do đó kiến trúc nâng cấp, dữ liệu seed ICTU, giao diện hiện đại, kịch bản kiểm thử và báo cáo phải thể hiện rõ dấu ấn kỹ thuật riêng, không trùng khuôn mẫu đại trà.
- **Google Docs 1 (Hướng dẫn chung):** `https://docs.google.com/document/d/1_OPq5rZ58U0gl0RnHVXdrfMG8eziT3jj/edit` (khớp nội dung `HUONG-DAN-CHUNG.md`).
- **Google Docs 2 (Đề tài 20):** `https://docs.google.com/document/d/1vP2tSeXALVLopk0Na_WcKjlxEHrEcxhG/edit` (khớp nội dung `20-he-thong-thu-vien-dat-muon-sach.md`).
- **GitHub Repository công khai đã đăng ký:** `https://github.com/dtc245200452-hub/ptudpt-de20-library-reservation-system` (hiện có 8 commit ngày `16/11/2026`, head commit `ac5c898`).

### 1.3. Cơ cấu Điểm & Rubric Chấm Dự án Cuối học phần (Từ Sheet `Hướng dẫn`, `Cấu hình`, `Dự án`)
- **Trọng số tổng kết học phần:** Trung bình 9 buổi thực hành (`50%`) + **Dự án cuối học phần / Thi hết học phần (`50%`)**.
- **5 Tiêu chí chấm Dự án (Thang 10.0 điểm):**
  | Mã TC | Tên tiêu chí | Điểm tối đa | Trọng tâm đánh giá khi bảo vệ |
  | :---: | :--- | :---: | :--- |
  | **`TC1`** | **Chạy được** | **4.0** | Build sạch không lỗi trên `.NET 10` & Docker Compose; 5 container chạy độc lập qua Docker network; chạy đúng toàn bộ 8 chức năng chính và 5 API tối thiểu. |
  | **`TC2`** | **Kiểm thử** | **2.0** | Có bộ kiểm thử tự động (`xUnit` + script PowerShell) kiểm chứng có chủ đích: luồng E2E, validation, tranh chấp đồng thời (Race Condition đa luồng thật) không âm kho. |
  | **`TC3`** | **Thí nghiệm lỗi** | **2.0** | Chứng minh thực nghiệm khả năng chịu lỗi & tự phục hồi: dừng Worker tích lũy hàng đợi (`TN2`), Retry + cô lập Poison Message vào DLQ (`TN3`), dừng RabbitMQ Broker vẫn không mất đơn nhờ Outbox (`TN4`). |
  | **`TC4`** | **Bài mở rộng** | **1.0** | Chỉ được tính sau khi Core chạy đúng 100%: Retry + DLQ, Idempotent Consumer, Correlation ID xuyên suốt, Health Check chuẩn, Structured Logging, Auth (`JWT` + `X-Api-Key`), Pub/Sub Audit Subscriber & SignalR Realtime. |
  | **`TC5`** | **Git & nhật ký** | **1.0** | Mã nguồn trên GitHub đầy đủ, không rác `bin/obj/.env`, lịch sử commit phân tầng phản ánh quá trình phát triển thật, kèm `README.md` rõ ràng và Quyển Báo cáo BTL chuẩn ICTU. |

---

## MỤC 2. TOÀN VĂN YÊU CẦU ĐỀ BÀI, KỸ THUẬT CHUNG, SẢN PHẨM NỘP & TRỌNG TÂM VẤN ĐÁP

### 2.1. Yêu cầu Cốt lõi Đề tài 20 (Từ Google Docs 2 / `20-he-thong-thu-vien-dat-muon-sach.md`)
- **Kiến trúc tối thiểu bắt buộc:**
  ```text
  Client -> Library API -> RabbitMQ -> Reservation Worker -> Database
               |                              |
               +----------> Database <--------+
  ```
- **8 Chức năng chính bắt buộc (`CN-01` .. `CN-08`):**
  - `CN-01`: Tra cứu danh sách và chi tiết sách.
  - `CN-02`: Tra cứu số bản đang khả dụng.
  - `CN-03`: Gửi yêu cầu đặt mượn sách.
  - `CN-04`: Đưa yêu cầu vào RabbitMQ để xử lý.
  - `CN-05`: Worker kiểm tra số bản khả dụng và xác nhận hoặc từ chối yêu cầu.
  - `CN-06`: Cập nhật trạng thái `Pending`, `Reserved`, `Rejected`, `Borrowed`, `Returned`.
  - `CN-07`: Tra cứu trạng thái yêu cầu đặt mượn.
  - `CN-08`: Tra cứu danh sách sách đang mượn hoặc đã đặt của một người dùng.
- **5 API tối thiểu bắt buộc (`API-01` .. `API-05` — Giữ nguyên 100% URI & HTTP Method):**
  - `API-01`: `GET /books`
  - `API-02`: `GET /books/{id}`
  - `API-03`: `POST /reservations`
  - `API-04`: `GET /reservations/{id}`
  - `API-05`: `GET /users/{userId}/reservations`
- **Dữ liệu tối thiểu (`DL-01`):** Sách, số bản, người dùng, yêu cầu đặt mượn và trạng thái xử lý.

### 2.2. Yêu cầu Kỹ thuật Chung, Sản phẩm Nộp & Mở rộng (Từ Google Docs 1 / `HUONG-DAN-CHUNG.md`)
- **14 Yêu cầu kỹ thuật chung (`KT-01` .. `KT-14`):**
  - `KT-01`: Ngôn ngữ C#.
  - `KT-02`: Nền tảng `.NET 10`.
  - `KT-03`: API xây dựng bằng ASP.NET Core Minimal API.
  - `KT-04`: Client là Console App hoặc Web App.
  - `KT-05`: Sử dụng các công nghệ giao tiếp và middleware theo yêu cầu đề tài (REST, RabbitMQ; mở rộng thêm SignalR + Pub/Sub Topic Exchange).
  - `KT-06`: Cơ sở dữ liệu tự chọn phù hợp với bài toán (PostgreSQL 17).
  - `KT-07`: Sử dụng Git để quản lý mã nguồn.
  - `KT-08`: Các service phải được tổ chức và chạy độc lập theo kiến trúc của đề tài.
  - `KT-09`: Mỗi service `.NET` phải có `Dockerfile` riêng.
  - `KT-10`: Có `docker-compose.yml` để khởi chạy toàn bộ hệ thống.
  - `KT-11`: Các container giao tiếp với nhau qua Docker network và service name.
  - `KT-12`: Các cấu hình phụ thuộc môi trường (connection string, địa chỉ message broker, URL service, port) phải được tách khỏi mã nguồn.
  - `KT-13`: Có logging đủ để theo dõi luồng xử lý qua các thành phần chính của hệ thống.
  - `KT-14`: Hệ thống phải có khả năng tiếp tục hoạt động hoặc phục hồi hợp lý khi một thành phần tạm thời dừng hoạt động.
- **4 Yêu cầu sản phẩm nộp & bảo vệ (`SP-01` .. `SP-04`):**
  - `SP-01`: Quyển báo cáo bài tập lớn trình bày đầy đủ bài toán, phân tích yêu cầu, kiến trúc hệ thống, thiết kế thành phần, cơ chế giao tiếp phân tán, triển khai, kết quả thực nghiệm và đánh giá hệ thống.
  - `SP-02`: Mã nguồn đầy đủ upload lên GitHub (project, cấu hình, Dockerfile, `docker-compose.yml`, lịch sử commit thể hiện quá trình thực hiện).
  - `SP-03`: Tài liệu hướng dẫn cài đặt, build và chạy hệ thống trong `README.md` kèm sơ đồ kiến trúc và hình minh họa.
  - `SP-04`: Thi vấn đáp trực tiếp trên máy tính cá nhân có mã nguồn khớp 100% phiên bản trên GitHub; trực tiếp khởi chạy, minh họa chức năng chính và giải thích giao tiếp giữa các thành phần.
- **7 Hạng mục Yêu cầu mở rộng (`MR-01` .. `MR-07`):**
  - `MR-01`: Retry và dead-letter queue.
  - `MR-02`: Idempotent consumer.
  - `MR-03`: Correlation ID.
  - `MR-04`: Health check.
  - `MR-05`: Structured logging.
  - `MR-06`: Authentication / authorization.
  - `MR-07`: Thêm service hoặc subscriber phục vụ thống kê, audit hoặc các chức năng mở rộng phù hợp.

### 2.3. Trọng tâm Học thuật & Vấn đáp từ Đề cương & Tài liệu Bài 1–9
- **Ánh xạ MEP (Bài 1, 2, 3, 6, 7, 9):** Request–Response (REST) cho truy vấn/ra lệnh nhanh; Asynchronous Queue-Based (RabbitMQ Work Queue) cho xử lý giữ sách chống nghẽn; Event-Driven Pub/Sub (Topic Exchange `library.events`) để tách rời Audit/Stats và Notification; Realtime Push (SignalR) để đẩy kết quả về WebClient không cần polling.
- **Cơ chế RabbitMQ (Bài 6, 7):** Phân biệt `Ready` vs `Unacked`, lý do đặt `autoAck: false` và `PrefetchCount = 1`, vòng đời `BasicAckAsync` / `BasicNackAsync`, sự khác biệt wildcard `*` và `#` trong Topic Exchange, phạm vi & giới hạn của khử trùng lặp `EventId`/`MessageId`.
- **Bộ 4 Thí nghiệm lỗi chuẩn (Bài 6, 8):**
  - `TN1`: Luồng chuẩn End-to-End + truy vết `CorrelationId` xuyên API -> RabbitMQ -> Worker -> Audit/SignalR.
  - `TN2`: Dừng `reservation-worker` -> gửi nhiều đơn -> quan sát `Ready` tăng trên RabbitMQ Management -> bật lại Worker -> xác nhận tiêu thụ hết không mất đơn.
  - `TN3`: Kiểm thử Retry có giới hạn (`x-retry-count`) với lỗi hạ tầng và `Nack(requeue: false)` đưa Poison Message sang `book-reservations.dlq`.
  - `TN4`: Dừng `rabbitmq` -> gửi `POST /reservations` vẫn được ghi nhận `202 Accepted` vào `OutboxMessages` -> kiểm tra `/healthz` báo `Unhealthy` (`503`) -> bật lại `rabbitmq` -> `OutboxRelay` tự phát bù và Worker xử lý thành `Reserved`.
- **Vận hành Docker & CAP (Bài 8, 9):** DNS nội bộ (`postgres`, `rabbitmq`, `http://library-api:8080`) vs `localhost`; phân biệt container `Up/Running` với dịch vụ thực sự `Healthy`; đánh đổi Consistency vs Availability (CAP) — hệ thống ưu tiên Strong Consistency cho tồn kho sách (Atomic SQL trong Transaction PostgreSQL) và Eventual Consistency cho trạng thái xử lý bất đồng bộ + Audit/Realtime.

---

## MỤC 3. KIỂM TOÁN HIỆN TRẠNG DỰ ÁN DEMO & HỒ SƠ 7 LỖI NGHIÊM TRỌNG (`BUG-01` .. `BUG-07`)

### 3.1. Hiện trạng Kỹ thuật & Môi trường Máy Local
- **Cấu trúc Demo hiện có:** 5 project trong `LibrarySystem.sln` (`Library.Contracts`, `Library.Data`, `Library.Api`, `Library.Worker`, `Library.WebClient`), 3 `Dockerfile` multi-stage, `docker-compose.yml` (5 container trên `library-network`), `.env.example`, `.gitignore`, 4 script PowerShell (`setup-git.ps1`, `test-system.ps1`, `test-resilience.ps1`, `test-race-condition.ps1`).
- **Môi trường máy local đã kiểm chứng:**
  - OS: Windows + PowerShell 5.1
  - `.NET SDK`: `10.0.403` và `9.0.320`
  - `Docker`: `25.0.3` | `Docker Compose`: `v2.24.6-desktop.1`
  - `Git`: `2.55.0.windows.3`
  - **Cảnh báo xung đột cổng thực tế trên máy:** Container `edusubmit-rabbitmq` đang chạy và chiếm cổng host `5672` và `15672` -> cần script tiền kiểm (`start-and-check.ps1`) cảnh báo/hướng dẫn dừng container xung đột hoặc đổi cổng qua `.env`.
- **Điểm mạnh cần kế thừa:** Tách project sạch sẽ; đúng mô hình `202 Accepted`; Queue `durable: true`, message `Persistent = true`, `autoAck: false`, `PrefetchCount = 1`; Atomic SQL trừ kho ở Worker; `CorrelationIdMiddleware` có sẵn nền tảng.

### 3.2. Hồ sơ 7 Lỗi Nghiêm trọng Phát hiện trong Code Demo

1. **`BUG-01` [Compile Blocker — `CS1739`]: Sai chữ ký `AddRabbitMQ` tại `src/Library.Api/Program.cs:45`**
   - *Hiện trạng:* `Library.Api.csproj` dùng `RabbitMQ.Client 7.0.0` và `AspNetCore.HealthChecks.Rabbitmq 9.0.0`, còn `Program.cs:45` gọi `.AddRabbitMQ(rabbitConnectionString: rabbitConnectionString, ...)`.
   - *Nguyên nhân gốc:* Xác minh trực tiếp từ XML docs của gói `AspNetCore.HealthChecks.Rabbitmq 9.0.0` cho thấy overload nhận `rabbitConnectionString` **đã bị xóa**; chỉ còn 2 overload nhận `Func<IServiceProvider, IConnection>` và `Func<IServiceProvider, Task<IConnection>>`. Dự án hiện tại **không thể biên dịch** (`dotnet build` và `docker compose up --build` đều lỗi `CS1739`). Ngoài ra `AddRabbitMQ` gọi factory mỗi lần request `/healthz` nên bắt buộc phải trả về Singleton `IConnection` để tránh rò rỉ socket.

2. **`BUG-02` [Test-Breaking Bug]: Thiếu `JsonStringEnumConverter` làm hỏng cả 3 script kiểm thử**
   - *Hiện trạng:* `Library.Api/Program.cs` chưa cấu hình `JsonStringEnumConverter` cho Minimal API -> `ReservationStatus` serialize thành số nguyên `0, 1, 2, 3, 4`.
   - *Hậu quả:* Cả 3 script `test-system.ps1:52,58`, `test-resilience.ps1:38`, `test-race-condition.ps1:54` đều so sánh chuỗi (`-ne "Pending"`, `-eq "Reserved"`). Trong PowerShell, `0 -ne "Pending"` luôn `$true` ngay giây đầu tiên và `1 -eq "Reserved"` luôn `$false`, làm mọi kịch bản kiểm thử báo sai kết quả.

3. **`BUG-03` [Distributed Dual-Write Anomaly]: Ghi DB và Publish RabbitMQ không nguyên tử tại `src/Library.Api/Endpoints/ReservationEndpoints.cs:52-68`**
   - *Hiện trạng:* API gọi `db.SaveChangesAsync()` lưu `Pending` vào PostgreSQL trước rồi mới gọi `publisher.PublishReservationCreatedAsync(evt)`.
   - *Hậu quả:* Khi tắt RabbitMQ (`TN4`), API lưu đơn vào DB xong văng lỗi `500`, tạo ra bản ghi `Pending` mồ côi vĩnh viễn trong DB không bao giờ được xử lý khi RabbitMQ khởi động lại.

4. **`BUG-04` [Concurrency Bug]: `IChannel` không Thread-Safe trong Singleton `src/Library.Api/Services/RabbitMqPublisher.cs:14-150`**
   - *Hiện trạng:* `RabbitMqPublisher` là Singleton dùng chung 1 `_channel` nhưng `BasicPublishAsync` không có khóa đồng bộ hay Channel Pool.
   - *Hậu quả:* Khi bắn nhiều HTTP request đồng thời song song thật sự, các luồng tranh chấp frame AMQP trên cùng `IChannel` gây lỗi. Script `test-race-condition.ps1:38` hiện chạy tuần tự bằng `foreach` nên chưa phát hiện ra lỗi này.

5. **`BUG-05` [Torn Transaction & 0-Retry Bug]: Trừ kho ngoài Transaction & Nack thẳng DLQ tại `src/Library.Worker/ReservationConsumer.cs:156-162, 200-230`**
   - *Hiện trạng:* Lệnh `ExecuteSqlInterpolatedAsync` trừ `AvailableCopies` chạy auto-commit riêng lẻ trước `db.SaveChangesAsync()` cập nhật `Reservation.Status = Reserved`. Nếu Worker crash giữa 2 bước này, sách đã bị trừ nhưng đơn vẫn là `Pending` -> khi redeliver, check Idempotency thấy `Pending` nên **trừ kho lần 2**. Đồng thời khối `catch (Exception)` gọi ngay `BasicNackAsync(..., requeue: false)` với **0 lần Retry**, đẩy luôn lỗi tạm thời sang DLQ.

6. **`BUG-06` [Lost Update Bug]: Cộng kho trên RAM không nguyên tử khi Trả sách tại `src/Library.Api/Endpoints/ReservationEndpoints.cs:158-181`**
   - *Hiện trạng:* `PUT /reservations/{id}/return` nạp entity `Book` vào bộ nhớ EF Core, tính `AvailableCopies + 1` trên C# rồi `SaveChangesAsync()`.
   - *Hậu quả:* Nếu xảy ra đồng thời với Worker đang trừ kho bằng SQL trực tiếp (hoặc 2 request `return` gần nhau), EF Core ghi đè giá trị cũ của `AvailableCopies` gây Lost Update.

7. **`BUG-07` [UI, Hardcode, Git & Data Gaps]:**
   - `Library.WebClient` không có trang/modal xem chi tiết sách gọi `GET /books/{id}` (dù là `CN-01` & `API-02`).
   - `UserReservations.cshtml:93-96` rơi nhánh `else` hiển thị đơn `Pending` thành *"Đã giữ chỗ, chờ đến nhận"*.
   - Hardcode 2 user mã PTIT (`B22DCCN001`, `B22DCCN002`) ở cả Seed Data và 3 trang Razor Pages; thiếu API `GET /users` và `GET /reservations`; fix cứng 4 thể loại ở `Index.cshtml`.
   - Thư mục local thiếu `.git`; repo GitHub có 8 commit tạo hàng loạt trong 41 giây; `README.md:173` sót chữ `dbel/`; chưa có Quyển Báo cáo BTL chuẩn ICTU.

---

## MỤC 4. BẢNG ĐỐI CHIẾU KHOẢNG TRỐNG 1-1

| Mã YC | Nội dung yêu cầu | Trạng thái Demo | File/Module bị ảnh hưởng & Hành động khắc phục |
| :--- | :--- | :--- | :--- |
| `CN-01` | Tra cứu danh sách và chi tiết sách | `[Có nhưng chưa đầy đủ / còn lỗi]` | `BookEndpoints.cs` đủ API nhưng `Index.cshtml` thiếu giao diện xem chi tiết (`GET /books/{id}`) & fix cứng category -> Thêm Modal/Trang chi tiết sách + lọc động. |
| `CN-02` | Tra cứu số bản khả dụng | `[Đã đạt]` | Giữ nguyên và bổ sung cập nhật realtime qua SignalR. |
| `CN-03` | Gửi yêu cầu đặt mượn sách | `[Có nhưng chưa đầy đủ / còn lỗi]` | UI hardcode 2 user; thiếu chặn đặt trùng/giới hạn mượn -> Nạp user động từ `GET /users`, kiểm tra nghiệp vụ tại Worker. |
| `CN-04` | Đưa yêu cầu vào RabbitMQ | `[Có nhưng chưa đầy đủ / còn lỗi]` | `ReservationEndpoints.cs`, `RabbitMqPublisher.cs` lỗi `BUG-03`, `BUG-04` -> Triển khai Transactional Outbox + Thread-safe Publisher. |
| `CN-05` | Worker kiểm tra kho & xác nhận/từ chối | `[Có nhưng chưa đầy đủ / còn lỗi]` | `ReservationConsumer.cs` lỗi `BUG-05` -> Bọc DB Transaction + bảng `ProcessedMessages`. |
| `CN-06` | Cập nhật trạng thái `Pending`, `Reserved`, `Rejected`, `Borrowed`, `Returned` | `[Có nhưng chưa đầy đủ / còn lỗi]` | `ReservationEndpoints.cs` lỗi `BUG-06` khi trả sách -> Atomic SQL Update trong Transaction; mở rộng thêm `Cancelled`, `Expired`. |
| `CN-07` | Tra cứu trạng thái đặt mượn | `[Có nhưng chưa đầy đủ / còn lỗi]` | Lỗi `BUG-02` (Enum số nguyên); thiếu `GET /reservations` -> Bật `JsonStringEnumConverter` & thêm `GET /reservations`. |
| `CN-08` | Tra cứu sách đang mượn/đã đặt của 1 người dùng | `[Có nhưng chưa đầy đủ / còn lỗi]` | `UserReservations.cshtml:93-96` hiển thị sai `Pending` -> Sửa giao diện + thêm bộ lọc trạng thái. |
| `API-01..05` | 5 API tối thiểu bắt buộc | `[Đã đạt]` | Giữ nguyên 100% URI/Method/Status Code; chuẩn hóa JSON Enum dạng chuỗi. |
| `DL-01` | Dữ liệu tối thiểu | `[Có nhưng chưa đầy đủ / còn lỗi]` | `LibraryDbContext.cs` dùng mã SV PTIT & `EnsureCreatedAsync` -> Chuyển EF Core Migrations + Seed chuẩn ICTU (5 SV + 1 Thủ thư + 8 sách). |
| `KT-01..04` | C#, `.NET 10`, Minimal API, WebClient | `[Có nhưng chưa đầy đủ / còn lỗi]` | Lỗi biên dịch `BUG-01` & gói NuGet 9.0.x -> Nâng đồng bộ gói `.NET 10` & sửa `AddRabbitMQ`. |
| `KT-08..11` | Service độc lập, Dockerfile, Docker Compose, Docker network | `[Có nhưng chưa đầy đủ / còn lỗi]` | Thiếu `healthcheck` cho 3 service `.NET`, chạy root user, chưa tham số hóa cổng host -> Bổ sung non-root user, healthcheck & biến `.env` cho cổng. |
| `KT-12..13` | Tách cấu hình môi trường & Logging | `[Đã đạt]` | Giữ nguyên và nâng cấp thành Structured Logging. |
| `KT-14` & `TC3` | Chịu lỗi & tự phục hồi (`2.0đ`) | `[Có nhưng chưa đầy đủ / còn lỗi]` | Thiếu xử lý khi RabbitMQ tắt (`TN4`) & script lỗi `BUG-02` -> Transactional Outbox + 4 kịch bản `TN1..TN4`. |
| `TC2` | Kiểm thử & Concurrency (`2.0đ`) | `[Có nhưng chưa đầy đủ / còn lỗi]` | Chưa có `xUnit`; `test-race-condition.ps1` bắn tuần tự -> Thêm `tests/Library.Tests` & bắn đa luồng thật. |
| `MR-01` | Retry và Dead-Letter Queue | `[Có nhưng chưa đầy đủ / còn lỗi]` | `ReservationConsumer.cs` có DLQ nhưng 0 lần Retry -> Bổ sung Retry có giới hạn (`MaxRetryCount = 3`) + Exponential Backoff trước khi đẩy DLQ. |
| `MR-02` | Idempotent consumer | `[Có nhưng chưa đầy đủ / còn lỗi]` | Thiếu Transaction & bảng `ProcessedMessages` -> Bổ sung bảng `ProcessedMessages` (PK: `MessageId, ConsumerName`) trong cùng DB Transaction. |
| `MR-03` | Correlation ID | `[Có nhưng chưa đầy đủ / còn lỗi]` | WebClient chưa truyền/hiển thị `X-Correlation-Id` -> Đính kèm header từ WebClient & hiển thị trên UI để copy tra log. |
| `MR-04` | Health check | `[Làm lệch yêu cầu]` | `Program.cs:45` lỗi biên dịch `BUG-01` -> Sửa dùng Singleton `IConnection` + kiểm tra PostgreSQL, RabbitMQ & Outbox lag. |
| `MR-05` | Structured logging | `[Có nhưng chưa đầy đủ / còn lỗi]` | Mới dùng log text mặc định -> Cấu hình Structured Logging thống nhất giữa API & Worker (kèm `ServiceName`, `CorrelationId`, `ReservationId`). |
| `MR-06` | Authentication / Authorization | `[Chưa làm]` | Chưa bảo vệ API Thủ thư -> Bổ sung Auth kết hợp JWT Bearer (`POST /auth/login`) + `X-Api-Key` cho Role `Librarian`. |
| `MR-07` | Subscriber thống kê / audit / mở rộng | `[Chưa làm]` | Chưa có Pub/Sub -> Thêm Topic Exchange `library.events` fan-out tới `AuditEventSubscriber` (ghi `AuditLogs`) & `RealtimeNotificationSubscriber` (đẩy SignalR về WebClient). |
| `SP-01..04` & `TC5` | GitHub commit thật (`1.0đ`), README, Báo cáo BTL ICTU | `[Có nhưng chưa đầy đủ / còn lỗi]` | Mất `.git` local, chưa có báo cáo Word -> Khôi phục `.git` nối tiếp lịch sử `16/11/2026`, chuẩn hóa `README.md`, xuất Báo cáo `.docx` chuẩn ICTU + `DEMO_AND_VIVA_GUIDE.md`. |

---

## MỤC 5. HỒ SƠ 8 QUYẾT ĐỊNH KIẾN TRÚC ĐÃ CHỐT TỪ `/grill-me` (`ADR-01` .. `ADR-08`)

1. **`ADR-01` (Phạm vi & Quy mô Container):** Thực hiện **Gói Toàn diện 10/10 gói gọn trong 5 container Docker hiện có** (`postgres`, `rabbitmq`, `library-api`, `reservation-worker`, `web-client`). Không tách thêm container microservice thứ 6 để giữ vận hành gọn nhẹ và dễ giải thích vấn đáp, nhưng vẫn triển khai đủ toàn bộ `MR-01..MR-07` + SignalR Realtime.
2. **`ADR-02` (Can thiệp Code, EF Migrations & Chống Dual-Write):** Giữ nguyên khung 5 project hiện có + bổ sung project test `tests/Library.Tests`; giữ nguyên 100% chữ ký 5 API bắt buộc. Chuyển từ `EnsureCreatedAsync` sang **EF Core Migrations (`Database.MigrateAsync()`)** và triển khai **Transactional Outbox (`OutboxMessages` + `OutboxRelayService`)** để khi tắt RabbitMQ (`TN4`), `POST /reservations` vẫn ghi nhận `202 Accepted` an toàn và tự động phát bù message ngay khi RabbitMQ hoạt động trở lại.
3. **`ADR-03` (Máy trạng thái & Quy tắc Nghiệp vụ Thư viện):** Giữ nguyên 5 trạng thái cốt lõi (`Pending`, `Reserved`, `Rejected`, `Borrowed`, `Returned`) và mở rộng thêm `Cancelled` (`PUT /reservations/{id}/cancel`), `Expired` (Background `HoldExpirationSweeper` tự động thu hồi giữ chỗ quá hạn). Thời gian giữ chỗ cấu hình qua biến môi trường (`Reservation__HoldDurationSeconds`, mặc định `1800` giây = 30 phút để không làm gián đoạn lúc thuyết trình demo, có thể hạ xuống `15–30` giây khi chạy kịch bản test hết hạn). Chặn 1 độc giả giữ/mượn trùng cùng 1 đầu sách (kiểm tra nguyên tử tại Worker) và giới hạn tối đa `5` cuốn đang giữ (`Reserved`) hoặc đang mượn (`Borrowed`) trên mỗi độc giả.
4. **`ADR-04` (Bảo mật `MR-06` — Không cản trở chấm tự động):** Giữ truy cập mở cho 5 API bắt buộc của Độc giả (cùng `GET /users`, `GET /reservations`, `PUT /reservations/{id}/cancel`, `GET /healthz`). Áp dụng chính sách phân quyền `Librarian` cho các thao tác quản trị (`PUT /reservations/{id}/borrow`, `PUT /reservations/{id}/return`, `POST /books`, `GET /audit-logs`, `GET /stats`), chấp nhận **cả JWT Bearer** (cấp qua `POST /auth/login`) **lẫn Header `X-Api-Key`** (cấu hình qua biến môi trường), tích hợp sẵn nút Authorize trên Swagger UI và công tắc chuyển đổi vai trò Độc giả / Thủ thư trên `Library.WebClient`.
5. **`ADR-05` (Môi trường Docker, Cổng mạng & Dữ liệu Seed ICTU):** Giữ dải cổng host mặc định chuẩn (`API: 5000`, `WebClient: 5001`, `PostgreSQL: 5432`, `RabbitMQ AMQP: 5672`, `RabbitMQ UI: 15672`) nhưng tham số hóa 100% qua `.env` kèm script tiền kiểm xung đột cổng (`scripts/start-and-check.ps1`). Nâng cấp Seed Data chuẩn ICTU gồm `Nguyễn Tuấn Đạt (DTC245200452)` + 4 sinh viên `CNTT K23C` mẫu + 1 Thủ thư + 8 đầu sách CNTT (giữ cuốn *"The Pragmatic Programmer (20th Anniversary)"* có đúng `1` bản duy nhất cho test Race Condition 5 người).
6. **`ADR-06` (Giao diện Hiện đại & Bộ Kiểm thử Thực chiến):** Nâng cấp `Library.WebClient` (Razor Pages) hiện đại (xem Chi tiết sách `GET /books/{id}`, SignalR cập nhật trạng thái & tồn kho realtime không cần F5, hiển thị & copy `X-Correlation-Id`, trang Dashboard Health & Audit Logs). Bổ sung `tests/Library.Tests` (`xUnit`), 6 script PowerShell chuẩn `TN1..TN4` + Race Condition song song đa luồng thật + tệp `requests.http`.
7. **`ADR-07` (Lịch sử Git & Hồ sơ Báo cáo BTL ICTU):** Khôi phục `.git` nối tiếp lịch sử 8 commit ngày `16/11/2026` từ `https://github.com/dtc245200452-hub/ptudpt-de20-library-reservation-system.git`; tạo các commit thực chất theo từng Phase (chỉ commit local, **không tự ý `git push`** trước khi sinh viên kiểm tra). Cập nhật `README.md`, biên soạn `docs/DEMO_AND_VIVA_GUIDE.md` và xuất Quyển Báo cáo BTL Word (`.docx`) chuẩn ICTU (đủ 4 chương, sơ đồ kiến trúc, bảng log thực nghiệm thật `TN1..TN4`, mục Minh chứng sử dụng AI Human-in-the-Loop).
8. **`ADR-08` (Thông tin Hành chính Bìa Báo cáo):** Áp dụng chính xác thông tin ở Mục 1.1 (`Trường Đại học Công nghệ Thông tin và Truyền thông`, `Khoa Công nghệ thông tin`, `Ngành Công nghệ thông tin - 7480201`, `GVHD: TS. Dương Thu Mây`, `SVTH: Nguyễn Tuấn Đạt - DTC245200452 - CNTT K23C`, `THÁI NGUYÊN, 2026`).

---

## MỤC 6. ĐẶC TẢ THIẾT KẾ KIẾN TRÚC & KỸ THUẬT CHI TIẾT CHO `/goal`

### 6.1. Sơ đồ Kiến trúc Đích & Luồng Thông điệp Đa mô hình (MEP)

Hệ thống kết hợp **3 mô hình trao đổi thông điệp (MEP)** trên nền đúng **5 container Docker**:
1. **Request–Response đồng bộ (REST HTTP):** `Library.WebClient` <-> `Library.Api` (tra cứu sách, lịch sử, gửi lệnh đặt/hủy/mượn/trả, kiểm tra `/healthz`).
2. **Asynchronous Point-to-Point Work Queue (RabbitMQ):** `Library.Api` (`OutboxRelayService`) -> Queue `book-reservations` -> `Library.Worker` (`ReservationConsumer`) + Dead-Letter Exchange `dlx.book-reservations` -> `book-reservations.dlq`.
3. **Event-Driven Pub/Sub + Realtime Push (RabbitMQ Topic Exchange + SignalR):** Sau khi `ReservationConsumer` (hoặc `HoldExpirationSweeper` / `Library.Api` Borrow-Return-Cancel) thay đổi trạng thái, sự kiện miền được phát lên Topic Exchange `library.events` với routing key `reservation.<status>` (vd: `reservation.reserved`, `reservation.rejected`, `reservation.borrowed`, `reservation.returned`, `reservation.cancelled`, `reservation.expired`) và phân phối đồng thời (fan-out) tới **2 queue độc lập**:
   - Queue `library.events.audit` (binding `reservation.*`) -> `AuditEventSubscriber` (trong `Library.Worker`) ghi bản ghi bất biến vào bảng `AuditLogs`.
   - Queue `library.events.realtime` (binding `reservation.*`) -> `RealtimeNotificationSubscriber` (trong `Library.Api`) gọi `IHubContext<ReservationHub>` đẩy thông báo thời gian thực `ReservationStatusChanged` về trình duyệt `Library.WebClient`.

```mermaid
flowchart LR
    subgraph Client["Container 5: web-client (Port 5001)"]
        UI["Library.WebClient<br/>Razor Pages + SignalR JS Client"]
    end

    subgraph Api["Container 3: library-api (Port 5000)"]
        REST["Minimal API Endpoints<br/>+ CorrelationId + JWT/ApiKey Auth<br/>+ HealthChecks (/healthz)"]
        OUTBOX["OutboxRelayService<br/>(BackgroundService)"]
        RTSUB["RealtimeNotificationSubscriber<br/>(BackgroundService)"]
        HUB["SignalR ReservationHub<br/>(/hubs/reservations)"]
    end

    subgraph MQ["Container 2: rabbitmq (Port 5672 / 15672)"]
        WQ["Work Queue: book-reservations<br/>(Durable, Prefetch=1, Manual ACK)"]
        DLQ["DLX -> DLQ:<br/>book-reservations.dlq"]
        EX["Topic Exchange:<br/>library.events"]
        QA["Queue: library.events.audit<br/>(binding: reservation.*)"]
        QR["Queue: library.events.realtime<br/>(binding: reservation.*)"]
    end

    subgraph Worker["Container 4: reservation-worker"]
        CONS["ReservationConsumer<br/>(Atomic SQL Tx + Idempotency + Retry)"]
        EXP["HoldExpirationSweeper<br/>(TTL Auto-Release)"]
        AUD["AuditEventSubscriber<br/>(Ghi AuditLogs)"]
    end

    subgraph Data["Container 1: postgres (Port 5432)"]
        DB[("PostgreSQL 17 (librarydb)<br/>Books | Users | Reservations<br/>OutboxMessages | ProcessedMessages | AuditLogs")]
    end

    UI -->|"1. REST HTTP + X-Correlation-Id"| REST
    REST -->|"2. Atomic Tx: Reservation(Pending) + Outbox"| DB
    OUTBOX -->|"3. Poll Pending Outbox & Thread-safe Publish"| WQ
    WQ -->|"4. Consume (autoAck=false)"| CONS
    CONS -->|"5. Atomic Tx: ProcessedMessages + Inventory SQL + Status"| DB
    CONS -.->|"Retry > MaxRetryCount / Poison"| DLQ
    CONS -->|"6a. Publish reservation.reserved/rejected"| EX
    EXP -->|"6b. Auto-Expire -> Restore Inventory & Publish"| EX
    REST -->|"6c. Borrow/Return/Cancel -> Publish"| EX
    EX --> QA --> AUD -->|"7a. Persist AuditLog"| DB
    EX --> QR --> RTSUB --> HUB ==>|"7b. WebSocket Push (No F5)"| UI
```

### 6.2. Thiết kế Cơ sở dữ liệu PostgreSQL (6 Bảng Chuẩn 3NF + EF Core Migrations)

Quản lý schema hoàn toàn bằng **EF Core Migrations** (`Database.MigrateAsync()` có retry lúc khởi động). Bật `CHECK` constraint ở tầng PostgreSQL để đảm bảo tuyệt đối toàn vẹn dữ liệu kể cả khi truy cập trực tiếp bằng SQL.

| Bảng | Các cột chính & Kiểu dữ liệu | Khóa, Index & Ràng buộc toàn vẹn |
| :--- | :--- | :--- |
| **`Books`** | `Id` (uuid PK), `Title` (varchar 250, NOT NULL), `Author` (varchar 200, NOT NULL), `Isbn` (varchar 50), `Category` (varchar 100), `Description` (text), `PublishYear` (int), `TotalCopies` (int, NOT NULL), `AvailableCopies` (int, NOT NULL), `CreatedAt` (timestamptz), `UpdatedAt` (timestamptz) | Unique Index `Isbn`; Check `TotalCopies >= 1`; Check `AvailableCopies >= 0 AND AvailableCopies <= TotalCopies`. |
| **`Users`** | `Id` (uuid PK), `FullName` (varchar 150, NOT NULL), `Email` (varchar 150, NOT NULL), `StudentCode` (varchar 50, NOT NULL), `Role` (varchar 30, NOT NULL: `"Reader"` / `"Librarian"`), `CreatedAt` (timestamptz) | Unique Index `StudentCode`, Unique Index `Email`. |
| **`Reservations`** | `Id` (uuid PK), `BookId` (uuid FK -> `Books.Id`), `UserId` (uuid FK -> `Users.Id`), `Status` (int: `Pending=0, Reserved=1, Rejected=2, Borrowed=3, Returned=4, Cancelled=5, Expired=6`), `RejectReason` (varchar 500), `CorrelationId` (varchar 100), `CreatedAt` (timestamptz), `ProcessedAt` (timestamptz?), `ExpiresAt` (timestamptz?), `BorrowedAt` (timestamptz?), `ReturnedAt` (timestamptz?), `CancelledAt` (timestamptz?) | FK `OnDelete(Restrict)`; Index `(Status)`, `(UserId, Status)`, `(BookId, Status)`, `(Status, ExpiresAt)` phục vụ `HoldExpirationSweeper`. |
| **`OutboxMessages`** | `Id` (uuid PK), `EventType` (varchar 120, NOT NULL), `Destination` (varchar 150, NOT NULL — queue hoặc exchange), `RoutingKey` (varchar 150, NOT NULL), `Payload` (text JSON, NOT NULL), `CorrelationId` (varchar 100), `CreatedAtUtc` (timestamptz, NOT NULL), `ProcessedAtUtc` (timestamptz?), `RetryCount` (int, default 0), `LastError` (varchar 1000?) | Filtered Index trên `CreatedAtUtc WHERE "ProcessedAtUtc" IS NULL` để `OutboxRelayService` quét cực nhanh. |
| **`ProcessedMessages`** | `MessageId` (uuid), `ConsumerName` (varchar 100), `ReservationId` (uuid?), `CorrelationId` (varchar 100), `ProcessedAtUtc` (timestamptz, NOT NULL) | Composite PK `(MessageId, ConsumerName)` — chốt chặn Idempotency tuyệt đối ở tầng DB. |
| **`AuditLogs`** | `Id` (uuid PK), `EventId` (uuid, NOT NULL), `EventType` (varchar 100, NOT NULL), `RoutingKey` (varchar 120, NOT NULL), `ReservationId` (uuid?), `BookId` (uuid?), `UserId` (uuid?), `Actor` (varchar 100), `Summary` (varchar 500), `PayloadJson` (text), `CorrelationId` (varchar 100), `OccurredAtUtc` (timestamptz, NOT NULL) | Unique Index `EventId` (idempotency cho Audit Subscriber); Index `OccurredAtUtc DESC`, `CorrelationId`. |

#### Dữ liệu Seed Chuẩn ICTU (GUID cố định cho độ ổn định 100% khi chạy test)
- **Độc giả (`Users` — Role `"Reader"`):**
  1. `11111111-1111-1111-1111-111111111111` — **Nguyễn Tuấn Đạt** | `DTC245200452` | `dtc245200452@ictu.edu.vn`
  2. `22222222-2222-2222-2222-222222222222` — **Trần Minh Quân** | `DTC245200453` | `dtc245200453@ictu.edu.vn`
  3. `33333333-3333-3333-3333-333333333333` — **Lê Thị Hồng Nhung** | `DTC245200454` | `dtc245200454@ictu.edu.vn`
  4. `44444444-4444-4444-4444-444444444444` — **Phạm Quang Huy** | `DTC245200455` | `dtc245200455@ictu.edu.vn`
  5. `55555555-5555-5555-5555-555555555555` — **Vũ Ngọc Ánh** | `DTC245200456` | `dtc245200456@ictu.edu.vn`
- **Thủ thư (`Users` — Role `"Librarian"`):**
  6. `99999999-9999-9999-9999-999999999999` — **Thủ thư Thư viện ICTU** | `LIB-ICTU-001` | `librarian@ictu.edu.vn`
- **Kho sách mẫu (`Books` — 8 đầu sách CNTT kinh điển):**
  1. `bbbbbbbb-0001-0000-0000-000000000001` — *Designing Data-Intensive Applications* (Martin Kleppmann) — `Distributed Systems` — `3/3` bản
  2. `bbbbbbbb-0002-0000-0000-000000000002` — *Clean Architecture: A Craftsman's Guide* (Robert C. Martin) — `Software Engineering` — `2/2` bản
  3. `bbbbbbbb-0003-0000-0000-000000000003` — *The Pragmatic Programmer (20th Anniversary)* (David Thomas, Andrew Hunt) — `Software Engineering` — **`1/1` bản (Sách chuyên dụng cho kịch bản test Race Condition 5 người)**
  4. `bbbbbbbb-0004-0000-0000-000000000004` — *Building Microservices: Designing Fine-Grained Systems* (Sam Newman) — `Architecture` — `4/4` bản
  5. `bbbbbbbb-0005-0000-0000-000000000005` — *Database System Concepts (7th Edition)* (Abraham Silberschatz, Henry F. Korth) — `Database` — `2/2` bản
  6. `bbbbbbbb-0006-0000-0000-000000000006` — *Distributed Systems: Principles and Paradigms (3rd Edition)* (Andrew S. Tanenbaum, Maarten van Steen) — `Distributed Systems` — `3/3` bản
  7. `bbbbbbbb-0007-0000-0000-000000000007` — *Software Architecture in Practice (4th Edition)* (Len Bass, Paul Clements, Rick Kazman) — `Architecture` — `2/2` bản
  8. `bbbbbbbb-0008-0000-0000-000000000008` — *Enterprise Integration Patterns* (Gregor Hohpe, Bobby Woolf) — `Messaging & Integration` — `2/2` bản

### 6.3. Đặc tả Toàn bộ REST API Endpoints, Auth Policy & SignalR Contract

- **Chuẩn JSON Serialization:** Đăng ký `JsonStringEnumConverter` toàn cục (`builder.Services.ConfigureHttpJsonOptions`) để mọi trường `status` trả về chuỗi rõ ràng (`"Pending"`, `"Reserved"`, `"Rejected"`, `"Borrowed"`, `"Returned"`, `"Cancelled"`, `"Expired"`).
- **Chuẩn Error Envelope:** Trả về JSON nhất quán (`ProblemDetails` hoặc `{ error, message, correlationId }`) kèm HTTP status chuẩn (`400`, `401`, `403`, `404`, `409`, `503`).
- **Chính sách Bảo mật `Librarian` (`MR-06`):**
  - Chấp nhận đồng thời 2 phương thức (Composite Authentication Scheme):
    1. `Authorization: Bearer <jwt_token>` (cấp từ `POST /auth/login` với tài khoản Thủ thư cấu hình qua biến môi trường `Auth__LibrarianUsername`, `Auth__LibrarianPassword`, `Auth__JwtSecret`).
    2. `X-Api-Key: <librarian_api_key>` (cấu hình qua `Auth__LibrarianApiKey`, thuận tiện cho WebClient server-side & PowerShell test scripts).

| Nhóm | Method & Route | Quyền truy cập | Chức năng & Mã phản hồi HTTP |
| :--- | :--- | :--- | :--- |
| **Core (Bắt buộc)** | `GET /books?search=&category=` | Public | `API-01`: Tra cứu danh sách sách & số bản khả dụng (`200 OK`). |
| **Core (Bắt buộc)** | `GET /books/{id:guid}` | Public | `API-02`: Chi tiết 1 cuốn sách kèm `Description`, `PublishYear`, `AvailableCopies` (`200 OK` / `404`). |
| **Core (Bắt buộc)** | `POST /reservations` | Public | `API-03`: Gửi đặt mượn `{ bookId, userId }`, ghi Atomic DB Tx (`Reservation(Pending)` + `OutboxMessage`), trả `202 Accepted` kèm `Location` & `X-Correlation-Id` (`400` / `404`). |
| **Core (Bắt buộc)** | `GET /reservations/{id:guid}` | Public | `API-04`: Tra cứu chi tiết & trạng thái 1 yêu cầu đặt mượn (`200 OK` / `404`). |
| **Core (Bắt buộc)** | `GET /users/{userId:guid}/reservations?status=` | Public | `API-05`: Danh sách sách đang mượn / đã đặt của 1 độc giả (`200 OK` / `404`). |
| **Bổ trợ Độc giả** | `GET /users` | Public | Lấy danh sách độc giả động cho dropdown trên WebClient (`200 OK`). |
| **Bổ trợ Độc giả** | `GET /books/categories` | Public | Lấy danh sách thể loại sách động từ DB (`200 OK`). |
| **Bổ trợ Độc giả** | `GET /reservations?status=&userId=&page=&pageSize=` | Public | Danh sách tổng hợp tất cả đơn đặt mượn phục vụ trang Quản lý (`200 OK`). |
| **Bổ trợ Độc giả** | `PUT /reservations/{id:guid}/cancel` | Public | Độc giả hủy đơn ở trạng thái `Pending` hoặc `Reserved`. Nếu đang `Reserved`, hoàn `+1 AvailableCopies` bằng Atomic SQL trong Transaction & phát sự kiện `reservation.cancelled` (`200 OK` / `400` / `404`). |
| **Xác thực** | `POST /auth/login` | Public | Đăng nhập Thủ thư `{ username, password }` -> trả `{ accessToken, expiresAtUtc, role: "Librarian" }` (`200 OK` / `401`). |
| **Quản trị Thủ thư** | `PUT /reservations/{id:guid}/borrow` | `Librarian` | Chuyển `Reserved` -> `Borrowed` trong Transaction (kiểm tra chưa hết hạn) & phát `reservation.borrowed` (`200 OK` / `400` / `401` / `404`). |
| **Quản trị Thủ thư** | `PUT /reservations/{id:guid}/return` | `Librarian` | Chuyển `Borrowed` -> `Returned`, chạy Atomic SQL cộng kho trong Transaction & phát `reservation.returned` (`200 OK` / `400` / `401` / `404`). |
| **Quản trị Thủ thư** | `POST /books` | `Librarian` | Thêm đầu sách mới vào kho thư viện (`201 Created` / `400` / `401` / `409`). |
| **Quan sát & Audit** | `GET /audit-logs?limit=50&correlationId=` | `Librarian` | Tra cứu nhật ký sự kiện phân tán từ bảng `AuditLogs` (`200 OK` / `401`). |
| **Quan sát & Audit** | `GET /stats` | `Librarian` | Thống kê tổng quan: tổng sách, tổng bản khả dụng, đếm đơn theo từng trạng thái, số Outbox đang chờ gửi (`200 OK` / `401`). |
| **Vận hành** | `GET /healthz` | Public | Health check JSON chi tiết gồm: `PostgreSQL`, `RabbitMQ` (Singleton `IConnection`), `OutboxBacklog` (`200 OK` / `503 Service Unavailable`). |
| **Realtime Hub** | `WS /hubs/reservations` | Public | SignalR Hub phát sự kiện `ReservationStatusChanged(ReservationStatusChangedNotification)` tới tất cả client khi có bất kỳ thay đổi trạng thái nào. |

### 6.4. Đặc tả 6 Giải thuật Hệ thống Phân tán Cốt lõi

1. **Giải thuật 1 — Transactional Outbox & `OutboxRelayService` (Giải quyết `BUG-03` & `TN4`):**
   - Trong `POST /reservations`: Mở `BeginTransactionAsync()`. Lưu `Reservation (Status = Pending)` và `OutboxMessage (Destination = "book-reservations", EventType = "ReservationCreatedEvent", Payload = JSON, CorrelationId)`. `CommitAsync()`.
   - Thử đánh thức `OutboxRelayService` ngay lập tức (qua `Channel<bool>` hoặc `SemaphoreSlim` signal) để độ trễ bình thường `< 50ms`.
   - `OutboxRelayService` (`BackgroundService` trong `Library.Api`) chạy vòng lặp định kỳ (mỗi `1` giây hoặc khi có tín hiệu): đọc batch tối đa 20 `OutboxMessages` chưa xử lý (`ProcessedAtUtc == null`, sắp theo `CreatedAtUtc`), publish qua `IRabbitMqPublisher` (Thread-safe). Thành công -> cập nhật `ProcessedAtUtc = DateTime.UtcNow`. Nếu RabbitMQ đang tắt -> tăng `RetryCount`, ghi `LastError`, đợi vòng sau; ngay khi RabbitMQ bật lại, toàn bộ đơn tồn đọng tự động được đẩy lên Queue không mất một đơn nào!

2. **Giải thuật 2 — Thread-Safe RabbitMQ Publisher & Topology Thống nhất (Giải quyết `BUG-04`):**
   - Dùng `SemaphoreSlim _publishLock = new(1, 1)` bao quanh `BasicPublishAsync` (hoặc tạo `IChannel` ngắn hạn từ Singleton `IConnection` đã mở sẵn) để đảm bảo 100% Thread-Safe dưới tải song song đa luồng.
   - Bật `AutomaticRecoveryEnabled = true`, `TopologyRecoveryEnabled = true`.
   - Khai báo thống nhất cùng 1 topology ở cả API và Worker:
     - Dead-Letter Exchange: `dlx.book-reservations` (`direct`, `durable: true`) -> bind `book-reservations.dlq` (`durable: true`).
     - Work Queue: `book-reservations` (`durable: true`, `x-dead-letter-exchange = dlx.book-reservations`, `x-dead-letter-routing-key = book-reservations.dlq`).
     - Domain Topic Exchange: `library.events` (`topic`, `durable: true`).
     - Audit Queue: `library.events.audit` (`durable: true`, bind `library.events` với key `reservation.*`).
     - Realtime Queue: `library.events.realtime` (`durable: true`, bind `library.events` với key `reservation.*`).

3. **Giải thuật 3 — Atomic Worker Transaction & Idempotent Consumer (Giải quyết `BUG-05` & `MR-02`):**
   - Trong `ReservationConsumer.ProcessReservationAsync`:
     1. Mở `await using var tx = await db.Database.BeginTransactionAsync(ct);`
     2. Chèn bản ghi kiểm tra vào `ProcessedMessages (MessageId = evt.MessageId, ConsumerName = "ReservationConsumer")`. Nếu đã tồn tại (hoặc `reservation.Status != Pending`) -> rollback/skip và `BasicAckAsync` (Idempotent 100%).
     3. Kiểm tra quy tắc nghiệp vụ `ADR-03` trong Transaction:
        - Nếu độc giả đã có đơn `Reserved` hoặc `Borrowed` cho **chính `BookId` này** -> cập nhật `Status = Rejected`, `RejectReason = "Độc giả đang giữ chỗ hoặc đang mượn cuốn sách này."`
        - Else nếu độc giả đã có `>= 5` đơn `Reserved` hoặc `Borrowed` -> cập nhật `Status = Rejected`, `RejectReason = "Độc giả đã đạt giới hạn tối đa 5 cuốn sách đang giữ/mượn."`
        - Else chạy Atomic SQL:
          ```sql
          UPDATE "Books"
          SET "AvailableCopies" = "AvailableCopies" - 1, "UpdatedAt" = NOW()
          WHERE "Id" = {evt.BookId} AND "AvailableCopies" > 0
          ```
          - Nếu `rowsAffected > 0`: `Status = Reserved`, `ProcessedAt = UtcNow`, `ExpiresAt = UtcNow.AddSeconds(holdDurationSeconds)`.
          - Nếu `rowsAffected == 0`: `Status = Rejected`, `RejectReason = "Sách đã hết bản khả dụng tại thời điểm xử lý."`, `ProcessedAt = UtcNow`.
     4. `await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);`
     5. Sau khi Commit DB thành công, phát Domain Event (`reservation.reserved` hoặc `reservation.rejected`) lên Topic Exchange `library.events` và gọi `BasicAckAsync`.

4. **Giải thuật 4 — Bounded Retry với Exponential Backoff + DLQ (Giải quyết `MR-01` & `TN3`):**
   - Lỗi `JsonException` / payload null / sai cấu trúc (Poison Message) -> không retry, gọi ngay `BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false)` để RabbitMQ đẩy qua `dlx.book-reservations` vào `book-reservations.dlq`.
   - Lỗi hạ tầng tạm thời (ví dụ DB timeout hoặc cờ test mô phỏng lỗi tạm thời) -> đọc header `x-retry-count` (mặc định `0`). Nếu `retryCount < MaxRetryCount` (mặc định `3`): đợi Exponential Backoff (`1s -> 2s -> 4s`), republish lại queue `book-reservations` với `x-retry-count = retryCount + 1` và `BasicAckAsync` bản gốc. Nếu `retryCount >= MaxRetryCount`: gắn header `x-last-error` rồi đẩy sang `dlx.book-reservations` (`book-reservations.dlq`) và `BasicAckAsync` (hoặc `BasicNackAsync(requeue: false)`).

5. **Giải thuật 5 — Atomic Inventory Restoration cho `Return`, `Cancel`, và `HoldExpirationSweeper` (Giải quyết `BUG-06`):**
   - Cả 3 thao tác (`PUT /reservations/{id}/return`, `PUT /reservations/{id}/cancel` khi đang `Reserved`, và `HoldExpirationSweeper` quét đơn `Reserved` có `ExpiresAt < UtcNow`) đều phải chạy trong **DB Transaction**:
     1. Cập nhật có điều kiện trạng thái đơn bằng Atomic SQL (`UPDATE "Reservations" SET "Status" = @newStatus, ... WHERE "Id" = @id AND "Status" = @expectedOldStatus`).
     2. Chỉ khi `rowsAffected == 1` mới chạy Atomic SQL hoàn kho:
        ```sql
        UPDATE "Books"
        SET "AvailableCopies" = LEAST("TotalCopies", "AvailableCopies" + 1), "UpdatedAt" = NOW()
        WHERE "Id" = @bookId
        ```
     3. Commit Transaction -> Phát sự kiện lên `library.events` (`reservation.returned`, `reservation.cancelled`, `reservation.expired`).
   - Đảm bảo tuyệt đối không bao giờ cộng kho 2 lần hay bị Lost Update.

6. **Giải thuật 6 — Singleton Health Check & Structured Logging (`BUG-01`, `MR-04`, `MR-05`):**
   - Đăng ký một `IRabbitMqConnectionProvider` Singleton quản lý `IConnection` dùng chung. HealthCheck `.AddRabbitMQ(async sp => await sp.GetRequiredService<IRabbitMqConnectionProvider>().GetConnectionAsync(), name: "RabbitMQ")` không bao giờ gây lỗi `CS1739` và không rò rỉ kết nối.
   - Bổ sung custom `IHealthCheck` kiểm tra `OutboxBacklog` (báo `Degraded` nếu có Outbox message tồn đọng quá 30 giây).
   - Bật Structured Logging nhất quán cho cả `Library.Api` và `Library.Worker` (kèm scope `ServiceName`, `CorrelationId`, `ReservationId`, hỗ trợ chuyển đổi `Simple` / `Json` qua biến môi trường).

### 6.5. Đặc tả Giao diện `Library.WebClient` & Cấu hình Docker / `.env`

- **Giao diện Razor Pages Hiện đại (`Library.WebClient`):**
  - Thiết kế thẩm mỹ hiện đại: Font `Plus Jakarta Sans` + `JetBrains Mono` (Google Fonts), bảng màu Slate/Indigo/Emerald tinh tế, hiệu ứng chuyển trạng thái mượt mà (toast notification + highlight dòng vừa đổi trạng thái).
  - **Trang 1 (`/` — Kho Sách):** Tìm kiếm theo tên/tác giả, lọc thể loại động từ `GET /books/categories`, nút **Xem chi tiết** mở Modal/Trang gọi `GET /books/{id}` hiển thị đầy đủ `Description`, `ISBN`, `PublishYear`, tồn kho; nút **Đặt mượn** nạp danh sách độc giả động từ `GET /users` (mặc định chọn `Nguyễn Tuấn Đạt - DTC245200452`).
  - **Trang 2 (`/Reservations` — Quản lý Đặt mượn Realtime):** Lọc theo trạng thái; hiển thị badge 7 trạng thái + mã `X-Correlation-Id` (nút copy 1 chạm) + đồng hồ đếm ngược thời gian giữ chỗ; tích hợp **SignalR JS (`@microsoft/signalr`)** kết nối tới `PublicApiBaseUrl/hubs/reservations` tự động cập nhật trạng thái `Pending -> Reserved / Rejected` ngay lập tức không cần F5; thanh chuyển đổi nhanh **Chế độ Độc giả / Thủ thư** (hiện nút `Hủy đặt` cho Độc giả và nút `Giao sách` / `Nhận trả sách` / `Thêm sách` cho Thủ thư có gửi `X-Api-Key` hoặc JWT).
  - **Trang 3 (`/UserReservations` — Lịch sử Độc giả):** Nạp danh sách độc giả động từ `GET /users`, sửa triệt để lỗi hiển thị sai trạng thái `Pending`, hỗ trợ lọc nhanh *"Đang giữ & Đang mượn"* vs *"Tất cả"*.
  - **Trang 4 (`/SystemMonitor` — Giám sát Hệ thống Phân tán):** Hiển thị trực quan kết quả `/healthz` (PostgreSQL, RabbitMQ, Outbox), thẻ thống kê từ `/stats`, và bảng luồng sự kiện `AuditLogs` mới nhất từ `AuditEventSubscriber` — công cụ cực mạnh khi trình bày bảo vệ.
- **Docker & `.env`:**
  - Tham số hóa cổng trong `docker-compose.yml`: `${API_PORT:-5000}:8080`, `${WEB_PORT:-5001}:8080`, `${POSTGRES_PORT:-5432}:5432`, `${RABBITMQ_PORT:-5672}:5672`, `${RABBITMQ_MGMT_PORT:-15672}:15672`.
  - Tách 2 biến cho `web-client`: `ApiBaseUrl=http://library-api:8080` (gọi nội bộ qua Docker network) và `PublicApiBaseUrl=http://localhost:${API_PORT:-5000}` (cho trình duyệt kết nối SignalR WebSocket).
  - Thiết lập non-root user (`USER $APP_UID`) trong 3 `Dockerfile`, bổ sung `healthcheck` cho `library-api` và `web-client` trong `docker-compose.yml`, không hardcode secret (mọi khóa đều có mẫu rõ ràng trong `.env.example`).

---

## MỤC 7. ĐẶC TẢ BỘ KIỂM THỬ TỰ ĐỘNG, 4 THÍ NGHIỆM LỖI & QUYỂN BÁO CÁO BTL CHUẨN ICTU

### 7.1. Bộ Unit & Integration Tests (`tests/Library.Tests` — xUnit)
Bổ sung `tests/Library.Tests/Library.Tests.csproj` vào `LibrarySystem.sln`, bao phủ các kịch bản cốt lõi chạy được qua `dotnet test`:
1. `ReservationStateMachineTests`: Kiểm tra chuyển đổi trạng thái hợp lệ/không hợp lệ (`Pending -> Reserved/Rejected/Cancelled`, `Reserved -> Borrowed/Cancelled/Expired`, `Borrowed -> Returned`, chặn chuyển ngược/sai trạng thái).
2. `BusinessRuleValidationTests`: Kiểm tra validation đầu vào (`BookId`/`UserId` không tồn tại -> `404`), chặn đặt trùng đầu sách, chặn vượt quá 5 cuốn đang giữ/mượn.
3. `IdempotencyAndConcurrencyTests`: Kiểm tra khử trùng lặp `ProcessedMessages` (gửi cùng `MessageId` 2 lần chỉ trừ kho 1 lần) và logic chống âm kho.
4. `AuthPolicyTests`: Kiểm tra 5 API tối thiểu mở công khai; `PUT .../borrow`, `PUT .../return`, `POST /books`, `GET /audit-logs` trả `401` khi thiếu credential và `200/201` khi có `X-Api-Key` hoặc JWT `Librarian` hợp lệ.
5. `JsonSerializationTests`: Xác nhận `ReservationStatus` serialize/deserialize đúng chuỗi (`"Pending"`, `"Reserved"`, ...).

### 7.2. Bộ 6 Script PowerShell Thực chiến (`scripts/`) & `requests.http`
1. **`scripts/start-and-check.ps1`**: Kiểm tra xung đột cổng host (như `edusubmit-rabbitmq` đang chiếm `5672`/`15672`), khởi chạy `docker compose up -d --build`, chờ `/healthz` trả `200 Healthy`, in ra toàn bộ URL truy cập.
2. **`scripts/test-system.ps1` (`TN1` — Luồng chuẩn E2E + Auth + Cancel + Correlation ID)**:
   - Kiểm tra `/healthz`, `GET /books`, `GET /books/{id}`, gửi `POST /reservations` với header `X-Correlation-Id` tự chọn -> đợi Worker xử lý thành `"Reserved"` -> test `PUT .../borrow` không có key bị `401`, có JWT/`X-Api-Key` thành `"Borrowed"` -> `PUT .../return` thành `"Returned"` và kiểm chứng `AvailableCopies` trở về nguyên vẹn -> test thêm 1 luồng `Reserve -> Cancel` hoàn kho -> kiểm tra `GET /audit-logs` có ghi nhận đủ sự kiện theo đúng `CorrelationId`.
3. **`scripts/test-resilience.ps1` (`TN2` — Dừng Worker & Tích lũy hàng đợi)**:
   - Dừng `reservation-worker` -> gửi 3 yêu cầu đặt mượn -> kiểm chứng API vẫn trả `202 Accepted`, DB là `"Pending"`, RabbitMQ Management API báo `messages_ready >= 3` -> bật lại `reservation-worker` -> kiểm chứng cả 3 đơn chuyển trạng thái xong xuôi và `messages_ready == 0`.
4. **`scripts/test-dlq-retry.ps1` (`TN3` — Retry có giới hạn & Dead-Letter Queue)**:
   - Đẩy 1 thông điệp JSON hỏng (Poison Message) vào `book-reservations` qua RabbitMQ Management HTTP API (hoặc cơ chế test) -> kiểm chứng Worker log cảnh báo, `BasicNackAsync(requeue: false)` và thông điệp xuất hiện trong `book-reservations.dlq` (`messages >= 1`), không làm sập hay tắc nghẽn queue chính (đơn hợp lệ tiếp theo vẫn xử lý bình thường).
5. **`scripts/test-broker-outage.ps1` (`TN4` — Mất RabbitMQ Broker & Tự phục hồi bằng Transactional Outbox)**:
   - Dừng container `rabbitmq` -> kiểm chứng `/healthz` báo `503 Unhealthy` (`RabbitMQ: Unhealthy`) -> gửi `POST /reservations` -> kiểm chứng API **vẫn trả `202 Accepted`** (không văng `500`, không mất đơn, lưu vào `OutboxMessages`) -> bật lại `rabbitmq` -> đợi `OutboxRelayService` tự động đẩy bù và Worker xử lý thành `"Reserved"`.
6. **`scripts/test-race-condition.ps1` (Tranh chấp đồng thời đa luồng thật)**:
   - Chọn sách *"The Pragmatic Programmer (20th Anniversary)"* (`1/1` bản) -> sử dụng **5 độc giả ICTU khác nhau** (`SeedUser1..5`) bắn **song song đa luồng thật sự** (`RunspacePool` / parallel jobs) vào `POST /reservations` cùng một thời điểm -> kiểm chứng: **đúng 1 đơn `"Reserved"`, đúng 4 đơn `"Rejected"`, `AvailableCopies == 0` (không bao giờ âm)** -> tự động hủy đơn thắng cuộc ở cuối script để hoàn trả lại `1/1` bản sạch sẽ cho lần demo tiếp theo!
7. **`requests.http`**: Bộ HTTP request mẫu chạy trực tiếp trên VS Code REST Client / Visual Studio / Rider.

### 7.3. Đặc tả Quyển Báo cáo BTL Chuẩn ICTU & Hướng dẫn Vấn đáp
- **Tệp xuất ra:** `docs/Bao_Cao_BTL_De20_NguyenTuanDat_DTC245200452.docx` (kèm bản Markdown nguồn `docs/Bao_Cao_BTL_De20.md` và kịch bản bảo vệ `docs/DEMO_AND_VIVA_GUIDE.md`).
- **Quy chuẩn trình bày bắt buộc (từ `C:\Users\dathao\Desktop\ICTU\Quy_Dinh_Trinh_Bay_Bao_Cao_ICTU.md` & `ictu_personnel_and_organization.json`):**
  - Khổ giấy A4, lề **Trái `3.5 cm`**, **Trên `2.0 cm`**, **Dưới `2.0 cm`**, **Phải `2.0 cm`**.
  - Font **Times New Roman**, cỡ chữ nội dung **13 pt**, dãn dòng **1.5**, khoảng cách đoạn trước/sau `3 pt`, thụt lề đầu dòng `1.27 cm`, căn đều hai bên.
  - Tên Bảng đặt **TRÊN** bảng; Tên Hình đặt **DƯỚI** hình; Đánh số trang: Bìa không đánh số, phần mở đầu La Mã (`i, ii, iii`), phần nội dung chính Ả Rập (`1, 2, 3...`).
  - Trang bìa chính (có khung viền) & bìa phụ ghi đúng 100% thông tin ở Mục 1.1 kèm `logo_ictu.png`.
- **Cấu trúc đầy đủ Quyển Báo cáo:**
  1. Trang bìa chính -> Trang bìa phụ -> Nhận xét của Giảng viên hướng dẫn -> Lời cam đoan -> Lời cảm ơn -> Mục lục -> Danh mục từ viết tắt -> Danh mục bảng biểu -> Danh mục hình vẽ.
  2. **LỜI MỞ ĐẦU** (Đặt vấn đề, mục tiêu, phạm vi, phương pháp thực hiện).
  3. **CHƯƠNG 1: TỔNG QUAN VỀ BÀI TOÁN VÀ CƠ SỞ LÝ THUYẾT** (Bài toán đặt mượn sách thư viện phân tán; hạn chế của kiến trúc Monolithic; các mô hình trao đổi thông điệp MEP — Request-Response, Asynchronous Queue, Pub/Sub, Realtime Push; phân tích đánh đổi CAP theorem & công nghệ `.NET 10`, PostgreSQL, RabbitMQ, SignalR, Docker).
  4. **CHƯƠNG 2: PHÂN TÍCH YÊU CẦU VÀ THIẾT KẾ KIẾN TRÚC HỆ THỐNG** (Phân tích yêu cầu chức năng `CN-01..08`, phi chức năng `KT-01..14`, mở rộng `MR-01..07`; Kiến trúc tổng thể 5 container & sơ đồ luồng end-to-end; Thiết kế CSDL 6 bảng 3NF & ERD; Thiết kế REST API & SignalR Contract; Thiết kế 6 giải thuật phân tán cốt lõi: Outbox, Thread-safe AMQP, Atomic Worker Transaction + Idempotency, Bounded Retry + DLQ, Atomic Inventory Restoration, Auth & Correlation Tracing).
  5. **CHƯƠNG 3: TRIỂN KHAI XÂY DỰNG HỆ THỐNG VÀ MINH CHỨNG SỬ DỤNG AI** (Cấu trúc Solution & các module; Hiện thực các thành phần cốt lõi kèm trích đoạn mã nguồn tiêu biểu; Đóng gói Docker Multi-stage & Docker Compose; **Mục 3.8: Minh chứng sử dụng Trí tuệ nhân tạo theo cơ chế Human-in-the-Loop** theo Quyết định 147/QĐ-ĐHCNTT&TT của ICTU — ghi rõ vai trò hỗ trợ, prompt, kiểm toán phát hiện 7 lỗi `BUG-01..BUG-07` và quy trình tự kiểm chứng của sinh viên).
  6. **CHƯƠNG 4: KIỂM THỬ, THÍ NGHIỆM LỖI VÀ ĐÁNH GIÁ HỆ THỐNG** (Kết quả chạy bộ Unit/Integration Tests `xUnit`; Bảng kết quả thực nghiệm chi tiết + log thực tế của 4 Thí nghiệm lỗi `TN1..TN4` và Thí nghiệm Tranh chấp đồng thời 5 luồng song song; Đánh giá ưu điểm, hạn chế còn tồn tại).
  7. **KẾT LUẬN VÀ HƯỚNG PHÁT TRIỂN** -> **TÀI LIỆU THAM KHẢO** (chuẩn IEEE `[1]`, `[2]` gồm Tanenbaum & van Steen 2021, Bass et al. 2021, Kleppmann 2017, Microsoft .NET 10 & RabbitMQ Docs) -> **PHỤ LỤC** (Cấu hình `docker-compose.yml`, danh mục lệnh chạy demo).

---

## MỤC 8. KẾ HOẠCH TRIỂN KHAI CHI TIẾT THEO TỪNG PHASE CHO `/goal` (CHECKLIST & QUY TẮC GIT)

> **Quy tắc Git trong `/goal` (`ADR-07`):**
> - Ở đầu Phase 1, khôi phục thư mục `.git` kết nối với `https://github.com/dtc245200452-hub/ptudpt-de20-library-reservation-system.git` và giữ nguyên toàn bộ 8 commit lịch sử ngày `16/11/2026` (commit gốc `ac5c898`), tuyệt đối **không xóa lịch sử cũ / không force-push**.
> - Sau mỗi Phase hoàn thành và vượt qua tiêu chí nghiệm thu, tạo 1–2 commit local rõ ràng theo chuẩn Conventional Commits (`fix:`, `feat:`, `test:`, `docs:`).
> - Cuối Phase 5 tạo thêm Git Tag chuẩn (`du-an-final`) và tệp nhật ký `DEVLOG.md` để điền đầy đủ cột `Tag / commit` trên Sheet `Dự án` và ăn trọn `1.0đ` tiêu chí `Git & nhật ký`.
> - **Không tự ý `git push`** lên GitHub ở cuối `/goal` nếu người dùng chưa yêu cầu; dừng lại báo kết quả để sinh viên rà soát rồi tự chạy push.

### Phase 1 — Khôi phục Git, Nâng cấp `.NET 10`, Vá `BUG-01..BUG-06` & Nền tảng Outbox/Migrations
- [ ] Khôi phục `.git` nối tiếp lịch sử `origin/main` (`ac5c898`), giữ nguyên các file hiện có và bổ sung `PROJECT_SPEC_AND_CONTEXT.md`.
- [ ] Cập nhật đồng bộ phiên bản NuGet tương thích `.NET 10` (`EF Core`, `Npgsql`, `AspNetCore.OpenApi`/`Swashbuckle`, `RabbitMQ.Client`, `AspNetCore.HealthChecks.*`).
- [ ] Mở rộng `Library.Contracts` (`ReservationStatus` thêm `Cancelled`, `Expired`; thêm `DomainEvent`, `BookDto`, `UserDto`, `AuthDto`, `AuditLogDto`, `StatsDto`, `ReservationStatusChangedNotification`).
- [ ] Mở rộng `Library.Data`: thêm Entity `OutboxMessage`, `ProcessedMessage`, `AuditLog`, mở rộng `Book`/`User`/`Reservation`, cấu hình Check Constraints & Indexes trong `LibraryDbContext`, cập nhật Seed Data chuẩn ICTU (5 SV + 1 Thủ thư + 8 sách), tạo EF Core Migration `InitialSchema` và chuyển startup sang `Database.MigrateAsync()`.
- [ ] Sửa dứt điểm `BUG-01` (Singleton `IRabbitMqConnectionProvider` + `AddRabbitMQ` async), `BUG-02` (`JsonStringEnumConverter`), `BUG-04` (Thread-safe `RabbitMqPublisher` & khai báo topology thống nhất).
- **DoD Phase 1:** `dotnet build LibrarySystem.sln` thành công 0 lỗi, 0 warning nghiêm trọng. Tạo commit local Phase 1.

### Phase 2 — Hoàn thiện Minimal API, Auth, Worker Retry/DLQ, Outbox Relay, Sweeper, Pub/Sub & SignalR
- [ ] Triển khai **Transactional Outbox** trong `POST /reservations` và `OutboxRelayService` (`BackgroundService`) trong `Library.Api`.
- [ ] Triển khai `PUT /reservations/{id}/cancel`, nâng cấp `PUT /reservations/{id}/borrow` & `PUT /reservations/{id}/return` dùng Atomic SQL + DB Transaction (`BUG-06`).
- [ ] Thêm các endpoint mở rộng: `GET /users`, `GET /books/categories`, `GET /reservations`, `POST /books`, `POST /auth/login`, `GET /audit-logs`, `GET /stats`, nâng cấp `GET /healthz` (Postgres + RabbitMQ + OutboxBacklog).
- [ ] Triển khai Composite Auth Policy `"Librarian"` (`JWT Bearer` + `X-Api-Key`) + tích hợp Swagger Authorize.
- [ ] Nâng cấp `ReservationConsumer` trong `Library.Worker`: bọc toàn bộ xử lý kho + quy tắc đặt trùng/giới hạn 5 cuốn + `ProcessedMessages` trong 1 DB Transaction (`BUG-05`), triển khai **Bounded Retry (3 lần Exponential Backoff) + DLQ**, phát domain event lên Topic Exchange `library.events`.
- [ ] Triển khai `HoldExpirationSweeper` (tự động thu hồi giữ chỗ quá hạn) & `AuditEventSubscriber` (consume `library.events.audit` -> ghi `AuditLogs`) trong `Library.Worker`.
- [ ] Triển khai `ReservationHub` (`/hubs/reservations`) & `RealtimeNotificationSubscriber` (consume `library.events.realtime` -> đẩy SignalR) trong `Library.Api`.
- [ ] Cấu hình Structured Logging thống nhất cho cả `Library.Api` và `Library.Worker`.
- **DoD Phase 2:** `dotnet build` xanh 100%, toàn bộ dịch vụ nền và endpoint đăng ký DI hợp lệ. Tạo commit local Phase 2.

### Phase 3 — Nâng cấp Giao diện `Library.WebClient` & Tối ưu Docker Operations
- [ ] Thiết kế lại `_Layout.cshtml` hiện đại (Google Fonts `Plus Jakarta Sans` & `JetBrains Mono`, thanh chuyển vai trò Độc giả / Thủ thư, badge kết nối SignalR Live).
- [ ] Nâng cấp `Index.cshtml(.cs)`: nạp danh mục & độc giả động từ API, thêm Modal xem chi tiết sách gọi `GET /books/{id}`, truyền `X-Correlation-Id`.
- [ ] Nâng cấp `Reservations.cshtml(.cs)`: tích hợp `@microsoft/signalr` cập nhật trạng thái & toast realtime không cần F5, hiển thị `X-Correlation-Id` (copy 1 chạm), đồng hồ hạn giữ chỗ, nút Hủy/Giao/Trả/Thêm sách theo đúng vai trò.
- [ ] Sửa lỗi hiển thị `Pending` tại `UserReservations.cshtml(.cs)` và nạp danh sách độc giả động.
- [ ] Xây dựng trang mới `SystemMonitor.cshtml(.cs)` hiển thị `/healthz`, `/stats` và dòng sự kiện `AuditLogs`.
- [ ] Tối ưu 3 `Dockerfile` (non-root user) và `docker-compose.yml` + `.env.example` (tham số hóa cổng, thêm `PublicApiBaseUrl`, thêm `healthcheck` cho các service).
- **DoD Phase 3:** Build thành công toàn bộ solution và Docker images. Tạo commit local Phase 3.

### Phase 4 — Kiểm thử Tự động (`xUnit`), 6 Script PowerShell & Kiểm chứng Thực nghiệm trên Docker
- [ ] Khởi tạo `tests/Library.Tests` (`xUnit`), viết và chạy pass 100% các nhóm test ở Mục 7.1 (`dotnet test`).
- [ ] Viết/nâng cấp đầy đủ 6 script PowerShell (`start-and-check.ps1`, `test-system.ps1`, `test-resilience.ps1`, `test-dlq-retry.ps1`, `test-broker-outage.ps1`, `test-race-condition.ps1` đa luồng thật) và tệp `requests.http`.
- [ ] Khởi chạy thực tế cả 5 container bằng Docker Compose (xử lý gọn xung đột cổng nếu có), chạy kiểm chứng trực tiếp tất cả kịch bản `TN1`, `TN2`, `TN3`, `TN4` và `Race Condition` và lưu lại số liệu/log thực tế để đưa vào Báo cáo.
- **DoD Phase 4:** `dotnet test` pass 100%, cả 5 container `healthy`, toàn bộ 5 kịch bản kiểm thử thực tế trên Docker pass 100%. Tạo commit local Phase 4.

### Phase 5 — Hoàn thiện `README.md`, Kịch bản Vấn đáp & Quyển Báo cáo BTL Chuẩn ICTU (`.docx`)
- [ ] Cập nhật toàn diện `README.md` (xóa sạch chữ `dbel/`, cập nhật sơ đồ Mermaid mới, bảng API đầy đủ, hướng dẫn `.env`/cổng, hướng dẫn 5 kịch bản test).
- [ ] Biên soạn `docs/DEMO_AND_VIVA_GUIDE.md` (kịch bản trình diễn 10 phút trên máy cá nhân + đáp án chi tiết 12 câu hỏi vấn đáp trọng tâm Bài 1–9).
- [ ] Sinh Quyển Báo cáo BTL chuẩn ICTU `docs/Bao_Cao_BTL_De20_NguyenTuanDat_DTC245200452.docx` (theo chuẩn tại `C:\Users\dathao\Desktop\ICTU`, đầy đủ Bìa chính/phụ, 4 Chương, sơ đồ kiến trúc, bảng kết quả thực nghiệm thật từ Phase 4, Mục 3.8 Minh chứng sử dụng AI Human-in-the-Loop, Tài liệu tham khảo IEEE).
- [ ] Rà soát `git status` & `git log --oneline` sạch sẽ (không chứa `bin/`, `obj/`, `.env`), tạo `DEVLOG.md`, gắn Git Tag `du-an-final` và dừng lại chờ sinh viên kiểm tra trước khi push lên GitHub.
