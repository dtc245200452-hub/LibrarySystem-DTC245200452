# BÀI TẬP LỚN: HỆ THỐNG THƯ VIỆN VÀ ĐẶT MƯỢN SÁCH PHÂN TÁN
### Học phần: Phát triển ứng dụng phân tán — Đề tài 20 — Lớp CNTT K23C

- **Trường:** Trường Đại học Công nghệ Thông tin và Truyền thông (ICTU)
- **Khoa:** Khoa Công nghệ thông tin
- **Giảng viên hướng dẫn:** TS. Dương Thu Mây (`dtmay@ictu.edu.vn`)
- **Sinh viên thực hiện:** Nguyễn Tuấn Đạt — MSSV: `DTC245200452` — Lớp: `CNTT K23C`
- **Repository GitHub:** `https://github.com/dtc245200452-hub/LibrarySystem-DTC245200452`

---

## 1. Giới thiệu bài toán & Điểm nổi bật kiến trúc

Hệ thống thư viện phân tán cho phép độc giả tra cứu danh mục & chi tiết sách, theo dõi tồn kho khả dụng và gửi yêu cầu đặt mượn bất đồng bộ. Kiến trúc đóng gói gọn trong **5 container Docker** (`postgres`, `rabbitmq`, `library-api`, `reservation-worker`, `web-client`), kết hợp **3 mô hình trao đổi thông điệp (MEP)**:

1. **Request–Response (REST Minimal API & GraphQL):** Tra cứu sách, lịch sử độc giả, truy vấn GraphQL chọn trường linh hoạt (`POST /graphql` có giới hạn độ sâu/kích thước), gửi lệnh đặt/hủy/mượn/trả và kiểm tra sức khỏe `/healthz`.
2. **Asynchronous Point-to-Point Work Queue (RabbitMQ Priority Queue + Transactional Outbox):** `POST /reservations` lưu nguyên tử `Reservation(Pending, Priority 1–3)` và `OutboxMessage` trong cùng Transaction PostgreSQL -> `OutboxRelayService` đẩy vào queue `book-reservations` (`x-max-priority: 3`) -> `ReservationConsumer` xử lý tuần tự (`PrefetchCount = 1`, `Manual ACK`), có **Bounded Retry 3 lần (Exponential Backoff)** và **Dead-Letter Queue (`book-reservations.dlq`)**.
3. **Event-Driven Pub/Sub + Realtime Push (Topic Exchange `library.events` + SignalR Groups):** Mọi chuyển đổi trạng thái được phát qua Outbox lên `library.events` (`reservation.*`), phân phối đồng thời tới `AuditEventSubscriber` (lưu `AuditLogs`) và `RealtimeNotificationSubscriber` (đẩy qua SignalR Hub `/hubs/reservations` theo các Group `catalog`, `user:{userId}`, `librarians` lên trình duyệt không cần F5).
4. **Bảo mật & Vận hành:** WebClient xác thực Thủ thư bằng JWT lưu trong Cookie `HttpOnly; SameSite=Lax`, CORS theo allowlist, HTTP Security Headers (`nosniff`, `X-Frame-Options`, `Referrer-Policy`), ẩn banner Kestrel, 3 Dockerfile non-root kèm `.dockerignore` và CI bảo mật GitHub Actions.

---

## 2. Sơ đồ kiến trúc hệ thống phân tán

```mermaid
flowchart TB
    UI["Library.WebClient<br/>Razor Pages + SignalR (5001)"]
    API["Library.Api (.NET 10)<br/>Minimal API + OutboxRelay + SignalR (5000)"]
    MQ["RabbitMQ 4<br/>Work Queue + DLQ + library.events"]
    WORKER["Library.Worker<br/>Consumer + Sweeper + AuditSubscriber"]
    DB[("PostgreSQL 17<br/>6 bảng 3NF (5432)")]

    UI -->|"1. REST API"| API
    API ==>|"8. SignalR Push"| UI
    API -->|"2. Outbox Tx"| DB
    API -->|"3. Publish"| MQ
    MQ -->|"7b. Realtime"| API
    MQ -->|"4. Consume"| WORKER
    WORKER -->|"5. Atomic SQL"| DB
    WORKER -->|"6. Domain Events"| MQ
```

---

## 3. Máy trạng thái vòng đời đặt mượn

```mermaid
stateDiagram-v2
    [*] --> Pending: POST /reservations (202)
    Pending --> Reserved: Còn sách (-1 kho)
    Pending --> Rejected: Hết sách / Vi phạm luật
    Pending --> Cancelled: Hủy đơn
    Reserved --> Borrowed: Giao sách (Thủ thư)
    Reserved --> Cancelled: Hủy giữ chỗ (+1 kho)
    Reserved --> Expired: Quá hạn TTL (+1 kho)
    Borrowed --> Returned: Trả sách (+1 kho)
```

---

## 4. Danh mục API & Bảo mật

Tài liệu Swagger UI tương tác: `http://localhost:5000/swagger` (hỗ trợ nút **Authorize** với cả `Bearer JWT` và `X-Api-Key`).

| Nhóm | Method | Endpoint | Quyền | Mô tả |
| :--- | :---: | :--- | :---: | :--- |
| **Core** | `GET` | `/books` | Public | Tra cứu danh sách sách (hỗ trợ `search`, `category`) |
| **Core** | `GET` | `/books/{id}` | Public | Tra cứu chi tiết 1 cuốn sách |
| **Core** | `POST` | `/reservations` | Public | Gửi đặt mượn (Transactional Outbox, hỗ trợ `priority` 1–3, trả `202 Accepted`) |
| **Core** | `GET` | `/reservations/{id}` | Public | Tra cứu trạng thái 1 yêu cầu đặt mượn |
| **Core** | `GET` | `/users/{userId}/reservations` | Public | Tra cứu danh sách sách đang mượn/đã đặt của 1 độc giả |
| **Bổ trợ** | `GET` | `/users`, `/books/categories`, `/reservations` | Public | Nạp danh sách động cho Web Client |
| **Bổ trợ** | `PUT` | `/reservations/{id}/cancel` | Public | Độc giả hủy đặt chỗ (hoàn kho nguyên tử nếu đang `Reserved`) |
| **Auth** | `POST` | `/auth/login` | Public | Đăng nhập Thủ thư nhận JWT Bearer Token |
| **Thủ thư** | `PUT` | `/reservations/{id}/borrow` | `Librarian` | Xác nhận giao sách (`Reserved` -> `Borrowed`) |
| **Thủ thư** | `PUT` | `/reservations/{id}/return` | `Librarian` | Nhận trả sách (`Borrowed` -> `Returned`, Atomic SQL cộng kho) |
| **Thủ thư** | `POST` | `/books` | `Librarian` | Thêm đầu sách mới vào kho thư viện |
| **Giám sát** | `GET` | `/audit-logs`, `/stats` | `Librarian` | Nhật ký sự kiện Pub/Sub & thống kê tổng quan |
| **Vận hành** | `GET` | `/healthz` | Public | Health check `PostgreSQL`, `RabbitMQ` (Singleton), `OutboxBacklog` |
| **Realtime** | `WS` | `/hubs/reservations` | Public / `Librarian` | SignalR Hub phân kênh theo Group (`catalog`, `user:{userId}` công khai; `librarians` yêu cầu quyền `Librarian`) |
| **GraphQL** | `POST` | `/graphql` | Public / `Librarian` | Chọn trường & lồng quan hệ (`books`, `book`, `reservations` công khai; `summary`, `users` yêu cầu quyền `Librarian`) |

---

## 5. Hướng dẫn cài đặt, build & khởi chạy

### Yêu cầu tiên quyết
- Docker Desktop + Docker Compose (để chạy trọn bộ 5 container).
- `.NET 10 SDK` (nếu muốn chạy `dotnet build` / `dotnet test` trực tiếp trên máy).

### Khởi chạy nhanh (tự động xử lý xung đột cổng)
```powershell
powershell -ExecutionPolicy Bypass -File scripts\start-and-check.ps1
```
*Lưu ý:* Script tự động kiểm tra nếu cổng `5672`/`15672` đang bận (ví dụ có container khác đang chạy) thì sẽ tự ánh xạ `library-rabbitmq` sang `5673`/`15673` trong tệp `.env` (không làm ảnh hưởng đến container bên ngoài).

Hoặc khởi chạy thủ công:
```powershell
docker compose up -d --build
docker compose ps
```

### Địa chỉ truy cập
- **Web Client (Razor Pages + SignalR, 100% offline assets):** `http://localhost:5001` *(dùng nút **Đăng nhập Thủ thư** trên thanh menu với tài khoản `librarian` để thao tác Giao sách, Nhận trả, Thêm sách và Giám sát)*
- **GraphQL Explorer (100% offline):** `http://localhost:5001/GraphqlExplorer`
- **Swagger UI:** `http://localhost:5000/swagger`
- **Health Check:** `http://localhost:5000/healthz`
- **RabbitMQ Management:** `http://localhost:15672` (hoặc `15673` nếu đổi cổng qua `.env`) — `guest` / `guest`

---

## 6. Bộ Kiểm thử Tự động & 4 Thí nghiệm Lỗi

### Kiểm thử đơn vị & tích hợp (`xUnit`)
```powershell
dotnet test LibrarySystem.sln -c Release
```

### 5 Kịch bản thực nghiệm trực tiếp trên Docker (`scripts/`)
1. **`TN1` — Luồng chuẩn E2E, Auth, Cancel & Audit:**
   ```powershell
   powershell -ExecutionPolicy Bypass -File scripts\test-system.ps1
   ```
2. **`TN2` — Dừng Worker, tích lũy hàng đợi `Ready` & tự phục hồi:**
   ```powershell
   powershell -ExecutionPolicy Bypass -File scripts\test-resilience.ps1
   ```
3. **`TN3` — Poison Message & Dead-Letter Queue (`book-reservations.dlq`):**
   ```powershell
   powershell -ExecutionPolicy Bypass -File scripts\test-dlq-retry.ps1
   ```
4. **`TN4` — Mất RabbitMQ Broker & tự phục hồi không mất đơn nhờ Transactional Outbox:**
   ```powershell
   powershell -ExecutionPolicy Bypass -File scripts\test-broker-outage.ps1
   ```
5. **Tranh chấp đồng thời 5 luồng song song thật (5 độc giả ICTU tranh 1 cuốn sách duy nhất):**
   ```powershell
   powershell -ExecutionPolicy Bypass -File scripts\test-race-condition.ps1
   ```

---

## 7. Cấu trúc thư mục dự án

```text
LibrarySystem-DTC245200452/
├── .github/workflows/             # CI bảo mật & kiểm thử tự động (ci-security.yml, codeql.yml)
├── src/
│   ├── Library.Contracts/         # DTOs, Enums (7 trạng thái), Events, RabbitMqTopology, LibraryJsonOptions
│   ├── Library.Data/              # 6 Entities 3NF, LibraryDbContext (Seed ICTU), EF Core Migrations
│   ├── Library.Api/               # Minimal API, GraphQL, OutboxRelay, Auth (JWT+ApiKey), SignalR Groups, HealthChecks
│   ├── Library.Worker/            # ReservationConsumer (Priority/Retry/DLQ), HoldExpirationSweeper, AuditEventSubscriber
│   └── Library.WebClient/         # Razor Pages (offline assets), Auth Cookie/JWT, SignalR, SystemMonitor, GraphqlExplorer
├── tests/
│   ├── Library.Tests/             # xUnit Unit & Integration Tests (13/13 Passed)
│   ├── Library.IntegrationTests/  # Kiểm thử tích hợp PostgreSQL & RabbitMQ (Testcontainers)
│   └── Library.E2ETests/          # Kiểm thử E2E giao diện WebClient
├── scripts/                       # Scripts PowerShell & .bat (start-and-check, TN1..TN4, race-condition, k6, ZAP)
├── docker-compose.yml             # Điều phối 5 container kèm healthchecks & tham số hóa cổng
├── .dockerignore                  # Loại trừ bin/obj/.git/.env/docs khỏi Docker build context
├── .env.example                   # Biến môi trường mẫu
├── requests.http                  # Bộ request HTTP & GraphQL mẫu
├── DEVLOG.md / PROGRESS_LOG.md    # Nhật ký phát triển & kết quả thực nghiệm
└── LibrarySystem.sln
```
