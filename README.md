# 🏸 SportHub Management System

Hệ thống quản lý chuỗi sân thể thao đa chi nhánh, bao gồm đặt sân trực tuyến, vận hành quầy POS, tổ chức buổi chơi tập thể (Social Sessions), giải đấu (Tournaments), và hệ thống tích điểm thành viên (Loyalty CRM).

---

## 🛠️ Công nghệ sử dụng

| Phần | Công nghệ |
|---|---|
| **Backend** | .NET 10 · Clean Architecture |
| **Database** | SQL Server (LocalDB khi dev) |
| **ORM** | Entity Framework Core 10 |
| **Xác thực** | JWT Bearer Token (BCrypt) |
| **Real-time** | SignalR WebSockets |
| **API Docs** | OpenAPI (Built-in .NET 10) |
| **Frontend** | React 18 + Vite + TypeScript |
| **Styling** | Tailwind CSS v3 + Vanilla CSS Variables |
| **State** | Zustand (persist localStorage) |
| **HTTP** | Axios (tự động gắn JWT) |

---

## 📦 Yêu cầu cài đặt trước

Đảm bảo máy bạn đã cài đặt đầy đủ các công cụ sau:

- [**.NET 10 SDK**](https://dotnet.microsoft.com/download) → Kiểm tra: `dotnet --version`
- [**Node.js >= 20**](https://nodejs.org/) → Kiểm tra: `node --version`
- [**SQL Server LocalDB**](https://learn.microsoft.com/en-us/sql/database-engine/configure-windows/sql-server-express-localdb) (Có sẵn khi cài Visual Studio) hoặc **SQL Server Express**
- [**Docker Desktop**](https://www.docker.com/products/docker-desktop/) (nếu chạy SQL Server bằng Docker Compose)
- [**EF Core CLI**](https://learn.microsoft.com/en-us/ef/core/cli/dotnet) → Cài bằng lệnh:
  ```bash
  dotnet tool install --global dotnet-ef
  ```

---

## 🚀 Hướng dẫn cài đặt & Chạy lần đầu

### Bước 1: Clone dự án về máy
```bash
git clone https://github.com/vinh047/sporthub-management-system.git
cd sporthub-management-system
```

### Bước 2: Cấu hình Backend

Khi chạy .NET trên máy cá nhân, cấu hình nằm trong
`backend/src/SportHub.API/appsettings.Development.json`. Mặc định dự án dùng
SQL Server LocalDB, không cần Docker:

```powershell
sqllocaldb start MSSQLLocalDB
```

Kiểm tra `ConnectionStrings:DefaultConnection` và thay `Jwt:Secret` bằng một
chuỗi ngẫu nhiên tối thiểu 32 ký tự.
Ở môi trường khác Development, `appsettings.json` không chứa khoá: đặt
`Jwt__Secret` và `PasswordReset__OtpSecret` (≥ 32 byte) qua biến môi trường
hoặc `dotnet user-secrets`; API dừng ngay khi khởi động nếu thiếu. Tài khoản demo
chỉ tự tạo khi `Auth:EnableDemoAccounts=true` (đã bật trong appsettings.Development.json).
Để thanh toán VNPay sandbox, cần cấu hình `VNPay:TmnCode`, `VNPay:HashSecret`,
`VNPay:ReturnUrl` và `VNPay:IpnUrl`; hai URL callback phải dùng HTTPS, trong đó
`IpnUrl` phải công khai để máy chủ VNPay truy cập. `VNPay:PaymentUrl` mặc định
trỏ tới sandbox. Không lưu thông tin merchant thật trong source control.

**Docker Compose là tùy chọn riêng.** Chỉ khi chạy bằng Docker mới cần cung cấp
`MSSQL_SA_PASSWORD` và `JWT_SECRET` qua biến môi trường hoặc file `.env`; API
chạy trực tiếp bằng `dotnet run` không nạp file `.env`.

Nếu chọn Docker Compose:

```bash
docker compose up -d sqlserver
docker compose ps
```

Compose dùng `MSSQL_SA_PASSWORD` để khởi động SQL Server và `JWT_SECRET` cho API
trong container. Với VNPay, đặt thêm `VNPay__TmnCode`, `VNPay__HashSecret`,
`VNPay__ReturnUrl` và `VNPay__IpnUrl` trong `.env`; khi phát triển trên máy cá
nhân, dùng một HTTPS tunnel công khai cho callback thay vì `localhost`.

Dừng SQL Server khi không dùng:

```bash
docker compose down
```

Volume `sporthub-sqlserver-data` được giữ lại khi dừng container. Chỉ thêm
`-v` khi muốn xóa toàn bộ dữ liệu local:

```bash
docker compose down -v
```

**2.1. Khởi tạo Database (Chỉ chạy lần đầu tiên)**

```bash
cd backend

# Tạo Migration từ Entities (nếu chưa có)
dotnet ef migrations add InitialCreate --project src/SportHub.Infrastructure --startup-project src/SportHub.API

# Áp dụng Migration, tạo database thực tế
dotnet ef database update --project src/SportHub.Infrastructure --startup-project src/SportHub.API
```

> Sau khi chạy, database `SportHubDb` sẽ được tạo tự động trên SQL Server đã cấu hình
> (LocalDB hoặc Docker Compose).

**2.2. Chạy Backend**

```bash
cd backend/src/SportHub.API
dotnet run
```

Khi thấy dòng `Now listening on: http://localhost:5000` là Backend đã hoạt động.

| Endpoint | URL |
|---|---|
| API Base URL | `http://localhost:5000` |
| API Documentation | `http://localhost:5000/openapi/v1.json` |

---

### Bước 3: Cài đặt & Chạy Frontend

```bash
# Từ thư mục gốc dự án, cài đặt toàn bộ workspace
pnpm install

# Chạy Development Server
pnpm dev:frontend
```

Truy cập: **`http://localhost:5173`**

### Các lệnh phát triển nhanh

Các lệnh sau được khai báo trong `package.json` ở thư mục gốc:

| Lệnh | Mục đích |
|---|---|
| `pnpm setup` | Cài dependencies và khởi động SQL Server Docker |
| `pnpm dev` | Chạy đồng thời backend và frontend |
| `pnpm dev:backend` | Chỉ chạy backend .NET |
| `pnpm dev:frontend` | Chỉ chạy frontend Vite |
| `pnpm build` | Build backend và frontend |
| `pnpm lint` | Lint frontend |
| `pnpm test:backend` | Chạy test backend |
| `pnpm migrate` | Áp dụng EF Core migrations |
| `pnpm db:up` / `pnpm db:down` | Bật / tắt SQL Server Docker |
| `pnpm db:logs` | Xem log SQL Server |

---

## 📂 Cấu trúc thư mục dự án

```text
sporthub-management-system/
├── backend/
│   └── src/
│       ├── SportHub.Domain/         # Entities (DB Tables), Enums, Domain Exceptions
│       │   └── Entities/
│       │       ├── Auth/            # User, Role, Permission, StaffProfile
│       │       ├── Booking/         # Booking, BookingDetail, CheckInLog
│       │       ├── Facility/        # Facility, Court, Sport, PricePolicy
│       │       ├── Social/          # SocialSession, SocialParticipant
│       │       ├── Tournament/      # Tournament, TournamentTeam, TournamentMatch
│       │       ├── Loyalty/         # Promotion, UserVoucher, LoyaltyHistory
│       │       ├── Player/          # PlayerProfile, ReputationHistory, SkillRatingHistory
│       │       ├── Payment/         # PaymentTransaction, PaymentMethod
│       │       └── Notifications/   # UserNotification, NotificationTemplate
│       ├── SportHub.Application/    # Business Logic: Services, DTOs, Interfaces
│       ├── SportHub.Infrastructure/ # EF Core, JWT, SignalR, Background Jobs
│       └── SportHub.API/            # Controllers, Middleware, Program.cs
├── frontend/
│   └── src/
│       ├── api/         # axiosInstance.ts, authApi.ts, bookingApi.ts, ...
│       ├── components/  # Các component dùng chung (Button, Modal, Table, ...)
│       ├── hooks/       # useSignalR.ts, useCourtStatus.ts
│       ├── pages/       # Các màn hình (LoginPage, BookingPage, AdminDashboard, ...)
│       ├── store/       # authStore.ts (Zustand)
│       ├── utils/       # authGuard.tsx (ProtectedRoute)
│       ├── App.tsx      # Cấu hình Router chính
│       └── index.css    # Design System (CSS Variables + Tailwind Directives)
└── docs/
    ├── backend_development_guide.md  # Hướng dẫn code Backend
    ├── frontend_development_guide.md # Hướng dẫn code Frontend
    ├── complex_feature_example.md    # Ví dụ chức năng đầy đủ end-to-end
    └── task_allocation_plan.md       # Kế hoạch phân chia công việc
```

---

## 👥 Phân công & Tài liệu tham khảo

| Dev | Module phụ trách | Tài liệu |
|---|---|---|
| **Dev 1 (Leader)** | Booking Core, Hold Slot, Background Jobs | [Kế hoạch chi tiết](docs/task_allocation_plan.md) |
| **Dev 2** | Auth, Staff Profiles, Notifications | [Hướng dẫn Backend](docs/backend_development_guide.md) |
| **Dev 3** | Facility, Court, Dynamic Pricing | [Hướng dẫn Backend](docs/backend_development_guide.md) |
| **Dev 4** | Social Sessions, Tournaments, AI Skill Rating | [Ví dụ End-to-End](docs/complex_feature_example.md) |
| **Dev 5** | Payment, Check-in POS, Admin Dashboard | [Hướng dẫn Frontend](docs/frontend_development_guide.md) |

---

## 🔄 Quy trình Git cho Team

```bash
# 1. Kéo code mới nhất về trước khi bắt đầu làm việc
git pull origin main

# 2. Tạo branch mới cho tính năng của bạn (KHÔNG code thẳng trên main)
git checkout -b feature/ten-tinh-nang-cua-ban

# 3. Code, commit thường xuyên với message rõ ràng
git add .
git commit -m "feat: Thêm API đặt sân cho Player"

# 4. Push branch lên và tạo Pull Request để Leader review
git push origin feature/ten-tinh-nang-cua-ban
```

> **Quy tắc quan trọng:** Chỉ Leader mới được Merge PR vào nhánh `main`.

---

## ❓ Câu hỏi thường gặp

**Q: Chạy `dotnet run` bị lỗi `Cannot open database "SportHubDb"`?**
> A: Bạn chưa chạy lệnh tạo database. Hãy chạy `dotnet ef database update` ở Bước 2.2.

**Q: Frontend báo lỗi `Network Error` khi gọi API?**
> A: Đảm bảo Backend đang chạy ở port `5000`. Kiểm tra file `frontend/src/api/axiosInstance.ts` xem `baseURL` có đang trỏ đúng `http://localhost:5000/api` không.

**Q: Cần thêm một bảng mới vào Database?**
> A: Tạo Entity mới ở `SportHub.Domain/Entities/`, đăng ký `DbSet` trong `SportHubDbContext.cs`, sau đó chạy lại `dotnet ef migrations add TenMigration` và `dotnet ef database update`.

---

*Happy Coding! 🚀 — SportHub Team*
*Happy Coding!* 🚀
Hello world1
