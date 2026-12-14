# TÀI LIỆU ĐẶC TẢ YÊU CẦU PHẦN MỀM (SRS)
## HỆ THỐNG QUẢN LÝ CHUỖI SÂN THỂ THAO & GIẢI ĐẤU — SPORTHUB MANAGEMENT SYSTEM

**Phiên bản:** 2.0 (Full Functional Specification & End-to-End Flows)  
**Ngày cập nhật:** 13/12/2026  
**Kiến trúc:** Layered Clean Architecture (.NET 10) + React 19 SPA (TypeScript) + SignalR Real-time  

---

## MỤC LỤC
1. [Giới thiệu & Phạm vi hệ thống](#1-giới-thiệu--phạm-vi-hệ-thống)
2. [Mô tả tổng quan, Tác nhân & Công nghệ](#2-mô-tả-tổng-quan-tác-nhân--công-nghệ)
3. [Kiến trúc & Mô hình dữ liệu cốt lõi](#3-kiến-trúc--mô-hình-dữ-liệu-cốt-lõi)
4. [Đặc tả chi tiết Chức năng & Luồng xử lý (Full Flows)](#4-đặc-tả-chi-tiết-chức-năng--luồng-xử-lý-full-flows)
   - [4.1. Phân hệ 1: Xác thực, Tài khoản & Phân quyền RBAC](#41-phân-hệ-1-xác-thực-tài-khoản--phân-quyền-rbac)
   - [4.2. Phân hệ 2: Cơ sở, Môn thể thao, Sân, Bảo trì & Bảng giá động](#42-phân-hệ-2-cơ-sở-môn-thể-thao-sân-bảo-trì--bảng-giá-động)
   - [4.3. Phân hệ 3: Đặt sân trực tuyến & Chống xung đột HoldSlot 10 phút](#43-phân-hệ-3-đặt-sân-trực-tuyến--chống-xung-đột-holdslot-10-phút)
   - [4.4. Phân hệ 4: Quầy bán sân POS & Lễ tân Check-in / Check-out](#44-phân-hệ-4-quầy-bán-sân-pos--lễ-tân-check-in--check-out)
   - [4.5. Phân hệ 5: Thanh toán đa phân hệ (VNPay Sandbox & Tại quầy)](#45-phân-hệ-5-thanh-toán-đa-phân-hệ-vnpay-sandbox--tại-quầy)
   - [4.6. Phân hệ 6: Phòng giao lưu Social, Vé Social & Đánh giá trình độ](#46-phân-hệ-6-phòng-giao-lưu-social-vé-social--đánh-giá-trình-độ)
   - [4.7. Phân hệ 7: Tổ chức Giải đấu, Sinh nhánh đấu nhị phân & Live Bracket](#47-phân-hệ-7-tổ-chức-giải-đấu-sinh-nhánh-đấu-nhị-phân--live-bracket)
   - [4.8. Phân hệ 8: Khuyến mãi, Loyalty, CRM & Thông báo](#48-phân-hệ-8-khuyến-mãi-loyalty-crm--thông-báo)
   - [4.9. Phân hệ 9: Báo cáo Doanh thu, Lấp đầy sân & Quản trị hệ thống](#49-phân-hệ-9-báo-cáo-doanh-thu-lấp-đầy-sân--quản-trị-hệ-thống)
5. [Yêu cầu phi chức năng (NFR)](#5-yêu-cầu-phi-chức-năng-nfr)
6. [Hệ thống Tác vụ nền (Background Jobs) & SignalR Hubs](#6-hệ-thống-tác-vụ-nền-background-jobs--signalr-hubs)
7. [Danh mục Màn hình Giao diện Frontend](#7-danh-mục-màn-hình-giao-diện-frontend)

---

## 1. Giới thiệu & Phạm vi hệ thống

### 1.1. Mục đích
Tài liệu đặc tả đầy đủ các yêu cầu chức năng, luồng nghiệp vụ chi tiết từng bước (End-to-End Flows), quy tắc kiểm tra dữ liệu, yêu cầu phi chức năng và kiến trúc kỹ thuật của hệ thống **SportHub Management System**.

### 1.2. Phạm vi hệ thống
Hệ thống số hóa toàn bộ quy trình vận hành chuỗi cơ sở thể thao đa môn (Cầu lông, Pickleball, Tennis...) và kết nối cộng đồng người chơi thông qua 9 phân hệ:
1. **Xác thực & Phân quyền (Auth & RBAC)**
2. **Cơ sở, Sân bãi, Bảo trì & Giá động (Facility, Court & Pricing Engine)**
3. **Đặt sân trực tuyến (Online Booking & HoldSlot Real-time)**
4. **Bán sân tại quầy POS & Lễ tân Check-in / Check-out**
5. **Thanh toán đa phân hệ (Booking, Social Ticket, Tournament Fee)**
6. **Giao lưu cộng đồng & Ghép trận (Social Sessions & Skill Rating)**
7. **Tổ chức Giải đấu & Nhánh đấu trực tiếp (Tournament & Live Bracket)**
8. **Khuyến mãi, Loyalty, CRM & Thông báo (Promotions & Notifications)**
9. **Báo cáo phân tích & Quản trị hệ thống (Reports, Settings & Audit Logs)**

---

## 2. Mô tả tổng quan, Tác nhân & Công nghệ

### 2.1. Tác nhân hệ thống (Actors)
| Tác nhân | Vai trò | Phạm vi quyền hạn |
| :--- | :--- | :--- |
| **Guest** | Khách vãng lai | Xem danh sách cơ sở, bảng giá, giải đấu, Live Bracket; đặt sân trực tiếp tại quầy qua Lễ tân (POS). |
| **Player** | Người chơi (`PLAYER`) | Đăng ký/đăng nhập, đặt sân online, thanh toán VNPay, hủy đơn, dùng voucher, mua vé Social, đánh giá trình độ, đăng ký đội thi đấu giải. |
| **Staff** | Nhân viên / Lễ tân / Trọng tài (`STAFF`) | Chỉ thao tác tại **Cơ sở được phân công** (`StaffProfile.FacilityId`) theo quyền `StaffPermissionOverride`: bán sân POS, Check-in, Check-out, thu tiền, điểm danh Social, nhập tỉ số giải đấu. |
| **Admin** | Quản trị viên (`ADMIN`) | Toàn quyền trên toàn chuỗi cơ sở: quản lý cơ sở/sân/giá, nhân sự & phân quyền, khởi tạo giải & sinh nhánh đấu, xem báo cáo thống kê tổng hợp, cấu hình hệ thống & Audit Log. |

### 2.2. Công nghệ sử dụng (Tech Stack)
- **Backend:** `.NET 10.0` (`ASP.NET Core Web API`), `EF Core 10`, `SQL Server`, `JWT Bearer`, `SignalR`, `Serilog`, `Swagger`.
- **Frontend:** `React 19`, `TypeScript`, `Vite 8`, `Tailwind CSS 3`, `React Router v7`, `Zustand`, `Axios`, `Recharts`, `@microsoft/signalr`, `Lucide React`, `React Hot Toast`.
- **Payment Gateway:** VNPay Sandbox (xác thực chữ ký `HMAC-SHA512`).

---

## 3. Kiến trúc & Mô hình dữ liệu cốt lõi

### 3.1. Kiến trúc Clean Architecture 4 tầng
- **`SportHub.Domain`:** 40 Entities (kế thừa `BaseEntity`), 6 Enums (`BookingStatus`, `PaymentStatus`, `PaymentTransactionType`, `RefundStatus`, `CheckInChannel`, `SkillLevel`), Domain Exceptions (`400`, `403`, `404`, `409`).
- **`SportHub.Application`:** Services, Interfaces, `IUnitOfWork`, DTOs (`record`).
- **`SportHub.Infrastructure`:** `SportHubDbContext`, Repositories, VNPay Gateway, JWT Generator, 5 Background Jobs.
- **`SportHub.API`:** 28 Controllers (`ApiControllerBase`), 3 SignalR Hubs, Exception Middleware.

---

## 4. Đặc tả chi tiết Chức năng & Luồng xử lý (Full Flows)

---

### 4.1. Phân hệ 1: Xác thực, Tài khoản & Phân quyền RBAC

#### Danh mục chức năng chi tiết
| Mã | Tên chức năng | Tác nhân | Đầu vào & Quy tắc nghiệp vụ | Đầu ra |
| :--- | :--- | :--- | :--- | :--- |
| **F1.1** | Đăng ký tài khoản (`Register`) | Guest | Họ tên, Email (duy nhất), SĐT (duy nhất), Mật khẩu. Tự động gán Role `PLAYER` và tạo `PlayerProfile` (`ReputationScore = 100`, `LoyaltyPoints = 0`, `CurrentTier = Bronze`). | `AccessToken` + Thông tin User |
| **F1.2** | Đăng nhập (`Login`) | Player, Staff, Admin | Email/SĐT + Mật khẩu. Kiểm tra tài khoản không bị khóa (`IsActive == true`). | `AccessToken` (JWT chứa `UserId`, `Role`, `FacilityId`) |
| **F1.3** | Quên mật khẩu qua OTP (`Forgot/Reset Password`) | Player, Staff, Admin | Email đăng ký ➔ Sinh mã OTP 6 số có hạn (`OtpExpiryMinutes`), giới hạn gửi lại (`ResendCooldownSeconds`) và số lần nhập sai (`MaxAttempts`). Xác thực OTP đúng ➔ Đổi mật khẩu mới. | Thông báo đổi mật khẩu thành công |
| **F1.4** | Đổi mật khẩu & Cập nhật hồ sơ (`Profile`) | Player, Staff, Admin | Nhập mật khẩu cũ + mới; hoặc cập nhật họ tên, SĐT, ngày sinh (phục vụ `BirthdayVoucherJob`). | Hồ sơ cập nhật |
| **F1.5** | Quản lý nhân sự & Phân quyền chi tiết (`StaffPermissions`) | Admin | Tạo/sửa `StaffProfile` gắn với `FacilityId`; bật/tắt quyền riêng cho từng nhân viên thông qua `StaffPermissionOverride` (ghi đè lên `RolePermission`). | Danh sách quyền hiệu lực của Staff |

#### Luồng xử lý Quên mật khẩu OTP & Đăng nhập
```mermaid
sequenceDiagram
    actor U as Người dùng
    participant FE as Frontend (Login/Forgot)
    participant API as AuthController
    participant DB as SQL Server

    U->>FE: Nhập Email yêu cầu đặt lại mật khẩu
    FE->>API: POST /api/auth/forgot-password
    API->>DB: Kiểm tra giới hạn MaxRequestsPerHour & ResendCooldown
    API->>DB: Lưu PasswordResetOtp (Hash + ExpiryMinutes)
    API-->>FE: Trả về kết quả gửi OTP
    U->>FE: Nhập mã OTP + Mật khẩu mới
    FE->>API: POST /api/auth/reset-password
    API->>DB: Kiểm tra OTP hợp lệ & chưa quá MaxAttempts
    API->>DB: Cập nhật PasswordHash & đánh dấu OTP đã dùng
    API-->>FE: 200 OK (Đặt lại mật khẩu thành công)
```

---

### 4.2. Phân hệ 2: Cơ sở, Môn thể thao, Sân, Bảo trì & Bảng giá động

#### Danh mục chức năng chi tiết
| Mã | Tên chức năng | Tác nhân | Đầu vào & Quy tắc nghiệp vụ | Đầu ra |
| :--- | :--- | :--- | :--- | :--- |
| **F2.1** | Quản lý Cơ sở (`Facilities`) | Admin | Tên cơ sở, địa chỉ, số điện thoại, giờ mở/đóng cửa, trạng thái hoạt động. | Danh sách / Chi tiết `Facility` |
| **F2.2** | Quản lý Môn thể thao (`Sports`) | Admin | Tên môn (Cầu lông, Pickleball, Tennis...), mô tả, đơn vị tính sân. | Danh sách `Sport` |
| **F2.3** | Quản lý Sân (`Courts`) | Admin | Thuộc `FacilityId` & `SportId`, tên sân, loại bề mặt, trạng thái (`Active`/`Inactive`). | Danh sách `Court` |
| **F2.4** | Quản lý Lịch bảo trì (`CourtMaintenance`) | Admin, Staff | Chọn sân, khoảng thời gian `StartTime` – `EndTime`, lý do bảo trì. Hệ thống kiểm tra không cho tạo bảo trì đè lên lịch đã đặt hoặc tự động chặn đặt mới trong khoảng này. | Bản ghi `CourtMaintenance` |
| **F2.5** | Cấu hình Chính sách giá động (`Pricing Engine`) | Admin | Tạo `PricePolicy` theo Cơ sở + Môn thể thao + `PriceRuleDetail` theo khung giờ (`TimeSlotId`), đánh dấu `IsPeakHour` (Giờ vàng), hệ số/giá ngày thường vs cuối tuần. | Bảng giá áp dụng tự động khi đặt sân |

---

### 4.3. Phân hệ 3: Đặt sân trực tuyến & Chống xung đột HoldSlot 10 phút

#### Danh mục chức năng chi tiết
| Mã | Tên chức năng | Tác nhân | Quy tắc nghiệp vụ & Xử lý |
| :--- | :--- | :--- | :--- |
| **F3.1** | Xem Ma trận lịch sân (`CourtTimeGrid`) | Guest, Player | Hiển thị bảng ma trận Sân × Khung giờ theo Cơ sở, Môn và Ngày chơi kèm giá từng ô và trạng thái (`Available`, `Held`, `Booked`, `Maintenance`, `Social`). |
| **F3.2** | Giữ chỗ tạm thời (`HoldSlot` 10 phút) | Player | Dùng `IsolationLevel.Serializable` kiểm tra **4 tầng xung đột**: (1) Bảo trì sân, (2) Đơn `Held`/`Confirmed`/`Completed`, (3) Phiên Social, (4) Trận Giải đấu. Tạo đơn `Held` hết hạn sau 10 phút, áp dụng Voucher (nếu có) và phát SignalR `SlotHeld`. |
| **F3.3** | Xem danh sách đơn của tôi (`MyBookings`) | Player | Xem trạng thái đơn (`Held` kèm đồng hồ đếm ngược, `Confirmed`, `Completed`, `Cancelled`, `NoShow`), chi tiết các ca và nút thanh toán tiếp / hủy đơn. |
| **F3.4** | Hủy đơn đặt sân (`CancelBooking`) | Player | Kiểm tra chính sách thời gian trước giờ chơi. Tạo `BookingCancellation`, tính `RefundAmount` (nếu đủ điều kiện hoàn tiền), trả lại Voucher (nếu có) và phát SignalR `SlotReleased`. |

#### Full Flow: Đặt sân trực tuyến, Chống Race Condition & Thanh toán VNPay
```mermaid
flowchart TD
    A["Player mở BookingPage (Chọn Cơ sở, Môn, Ngày)"] --> B["Hiển thị CourtTimeGrid + Kết nối SignalR CourtStatusHub"]
    B --> C["Chọn các ô sân Available + Nhập mã Voucher (tùy chọn)"]
    C --> D["POST /api/bookings/hold (Transaction Serializable)"]
    D --> E{"Kiểm tra 4 tầng xung đột"}
    E -- "Trùng lịch / Bảo trì / Social / Giải" --> F["Rollback -> 409 Conflict (Thông báo ô sân vừa có người giữ)"]
    E -- "Hợp lệ" --> G["Tạo Booking (Status = Held, HoldExpiresAt = +10 phút)"]
    G --> H["Phát SignalR SlotHeld -> Cập nhật màu ô trên mọi trình duyệt"]
    H --> I{"Player thanh toán trong 10 phút?"}
    I -- "Quá 10 phút" --> J["HoldSlotExpiryJob tự động hủy đơn -> Phát SlotReleased"]
    I -- "Nhấn Thanh toán VNPay" --> K["POST /api/payment/bookings/{id}/vnpay -> Sang VNPay Sandbox"]
    K --> L["VNPay gọi Webhook GET /api/payment/vnpay/ipn"]
    L --> M["Xác thực HMAC-SHA512 -> Payment = Confirmed, Booking = Confirmed"]
    M --> N["Cộng LoyaltyPoints + Phát SignalR SlotBooked"]
```

---

### 4.4. Phân hệ 4: Quầy bán sân POS & Lễ tân Check-in / Check-out

#### Danh mục chức năng chi tiết
| Mã | Tên chức năng | Tác nhân | Đầu vào & Quy tắc nghiệp vụ | Đầu ra |
| :--- | :--- | :--- | :--- | :--- |
| **F4.1** | Tìm kiếm thành viên tại quầy POS | Staff, Admin | Nhập từ khóa (SĐT hoặc tên, >= 2 ký tự) qua `GET /api/pos/customers`. | Danh sách `PosCustomerDto` (`UserId`, `FullName`, `CurrentTier`, `LoyaltyPoints`, `ReputationScore`) |
| **F4.2** | Bán sân nhanh tại quầy (`POS Booking`) | Staff, Admin | Chọn Sân, Ngày, Danh sách khung giờ, Phương thức thanh toán tại quầy, Tên/SĐT khách và `CustomerUserId` (nếu chọn từ danh sách tìm kiếm). Đơn được `Confirmed` ngay, ghi `PaymentTransaction`, cộng điểm Loyalty cho thành viên và phát `SlotBooked`. | `BookingId`, `BookingCode`, `TotalAmount` |
| **F4.3** | Tra cứu & Danh sách ca sân trong ngày | Staff, Admin | Xem toàn bộ ca trong ngày theo Cơ sở (`today`) hoặc tìm nhanh theo Mã đơn / Tên / SĐT (`lookup`). | Danh sách `CheckInItem` |
| **F4.4** | Ghi nhận Check-in & Lịch sử Check-in | Staff, Admin | Check-in từng ca (`POST /api/pos/check-ins` hoặc `POST /api/checkin`) theo kênh `Manual`/`Phone`/`QRCode`; lưu `CheckInLog` (ai check-in, lúc nào) và xem lại ở bảng lịch sử. | `CheckInHistoryItemDto` |
| **F4.5** | Quản lý Hồ sơ đơn tại quầy Lễ tân | Staff, Admin | Bấm vào bất kỳ đơn nào để mở cửa sổ `ReceptionOrderModal` (`GET /api/checkin/bookings/{id}`): xem thông tin khách, hạng thành viên, các ca sân, lịch sử giao dịch. | `ReceptionBookingDetailDto` |
| **F4.6** | Thao tác nghiệp vụ trên Hồ sơ đơn | Staff, Admin | - `check-in-all`: Check-in tất cả ca còn lại.<br>- `DELETE details/{detailId}`: Hoàn tác (Undo) Check-in nếu bấm nhầm.<br>- `collect-payment`: Thu tiền còn thiếu tại quầy.<br>- `checkout`: Check-out trả sân, thu nốt tiền (nếu thiếu), chuyển `Completed`, cộng điểm Loyalty & `+2` điểm uy tín.<br>- `no-show`: Đánh dấu vắng mặt, chuyển `NoShow`, trừ `-10` điểm uy tín, mở lại sân trống.<br>- `cancel`: Hủy đơn tại quầy.<br>- `PUT customer`: Sửa tên/SĐT người nhận sân. | `ReceptionBookingDetailDto` cập nhật |

#### Full Flow: Bán sân POS & Vòng đời Lễ tân Check-in -> Check-out / No-Show
```mermaid
flowchart LR
    subgraph POS ["1. Bán sân tại quầy POS"]
        P1["Lễ tân nhập SĐT khách"] --> P2["GET /api/pos/customers"]
        P2 -- "Tìm thấy thành viên" --> P3["Chọn khách để tích điểm & lưu lịch sử"]
        P2 -- "Khách vãng lai" --> P4["Nhập Tên & SĐT mới"]
        P3 --> P5["POST /api/pos/bookings -> Confirmed + Cộng điểm + SignalR SlotBooked"]
        P4 --> P5
    end

    subgraph RECEPTION ["2. Lễ tân Quản lý đơn & Check-out"]
        R1["Khách tới sân -> Bấm vào đơn trên ReceptionPage"] --> R2["Mở cửa sổ Hồ sơ đơn (GET /api/checkin/bookings/{id})"]
        R2 --> R3{"Tình huống thực tế"}
        R3 -- "Khách nhận sân" --> R4["Check-in từng ca / Check-in all -> Ghi CheckInLog"]
        R4 --> R5["Hết giờ chơi -> Bấm Check-out trả sân"]
        R5 --> R6["Thu nốt công nợ -> Completed + Cộng Loyalty & +2 Uy tín"]
        R3 -- "Khách chưa trả tiền" --> R7["Bấm Thu tiền tại quầy (collect-payment)"]
        R3 -- "Khách không đến" --> R8["Bấm No-Show -> Trừ 10 Uy tín + SignalR SlotReleased"]
        R3 -- "Khách báo hủy" --> R9["Bấm Hủy đơn tại quầy -> Cancelled + SignalR SlotReleased"]
    end
```

---

### 4.5. Phân hệ 5: Thanh toán đa phân hệ (VNPay Sandbox & Tại quầy)

#### Danh mục chức năng chi tiết
| Mã | Tên chức năng | Phân hệ áp dụng | Quy tắc nghiệp vụ |
| :--- | :--- | :--- | :--- |
| **F5.1** | Khởi tạo giao dịch Booking VNPay | Đặt sân Online | Sinh mã `ReferenceCode` tiền tố `SH...`, lưu `PaymentTransaction` (`Pending`), trả về URL thanh toán VNPay Sandbox. |
| **F5.2** | Khởi tạo giao dịch Lệ phí Giải đấu VNPay | Giải đấu | Sinh mã `ReferenceCode` tiền tố `TN...`, kiểm tra đội đang `PendingPayment` và giải có `EntryFee > 0`, trả về URL VNPay Sandbox. |
| **F5.3** | Thanh toán Vé Social & Tại quầy POS | Social & POS | Lưu đồng bộ giao dịch vào `PaymentTransactions` (Tiền mặt, Chuyển khoản/QR hoặc VNPay) với `TransactionType = FullPayment`. |
| **F5.4** | Webhook VNPay IPN & Return URL | Booking & Giải đấu | `/api/payment/vnpay/ipn` tự động nhận diện tiền tố `TN` hoặc `SH`, kiểm tra chữ ký `HMAC-SHA512` và số tiền, chuyển giao dịch sang `Confirmed` và kích hoạt đơn/đội thành công. |

---

### 4.6. Phân hệ 6: Phòng giao lưu Social, Vé Social & Đánh giá trình độ

#### Danh mục chức năng chi tiết
| Mã | Tên chức năng | Tác nhân | Luồng & Quy tắc nghiệp vụ |
| :--- | :--- | :--- | :--- |
| **F6.1** | Tạo & Quản lý Phiên giao lưu (`SocialSession`) | Admin, Staff | Chọn Cơ sở, Môn, Sân áp dụng (`SocialSessionCourt`), Ngày/Giờ, giới hạn trình độ (`MinSkillLevel`–`MaxSkillLevel`), số người tối đa, giá vé/người. Hệ thống khóa các ô sân tương ứng trên `CourtTimeGrid` (`SocialReserved`). |
| **F6.2** | Mua vé tham gia Social (`SocialTickets`) | Player | Người chơi kiểm tra trình độ phù hợp, giữ vé (có thời hạn hết hạn nếu chưa thanh toán — xử lý bởi `SocialTicketHoldExpiryJob`) và thanh toán vé. |
| **F6.3** | Điểm danh Social (`SocialAttendance`) | Staff, Admin | Lễ tân xác nhận người chơi đã đến tham gia phiên Social tại quầy. |
| **F6.4** | Đánh giá trình độ chéo (`PlayerRatings`) | Player | Người chơi đánh giá trình độ (`NumericSkillRating`) của bạn chơi cùng phiên, ghi `SkillRatingHistory` và cập nhật lại `SkillLevel` trung bình. |

---

### 4.7. Phân hệ 7: Tổ chức Giải đấu, Sinh nhánh đấu nhị phân & Live Bracket

#### Danh mục chức năng chi tiết
| Mã | Tên chức năng | Tác nhân | Quy tắc nghiệp vụ |
| :--- | :--- | :--- | :--- |
| **F7.1** | Khởi tạo & Cập nhật Giải đấu (`Tournaments`) | Admin, Staff | Nhập Cơ sở, Môn, Tên giải, Thể thức (`Knockout`/`RoundRobin`/`GroupPlayoff`), Hạn đăng ký, Ngày thi đấu, `MaxTeams` (lũy thừa của 2: `4, 8, 16, 32`), `EntryFee`, Giải thưởng; chuyển trạng thái `OpenReg -> Ongoing -> Completed`. |
| **F7.2** | Đăng ký Đội & VĐV (`TournamentTeams/Athletes`) | Player | Người gọi là Đội trưởng (`IsCaptain = true`), thêm đồng đội bằng SĐT/UserId. Kiểm tra giải còn `OpenReg`, chưa hết hạn, chưa đủ `MaxTeams`, VĐV chưa trùng ở đội khác. Nếu `EntryFee > 0` ➔ `PendingPayment`; nếu miễn phí ➔ `Confirmed`. |
| **F7.3** | Thuật toán Sinh Nhánh Đấu Nhị Phân (`Binary Bracket`) | Admin, Staff | 1. Tính điểm hạt giống trung bình từ `NumericSkillRating` của VĐV trong mỗi đội, gán `SeedNumber` `1..N`.<br>2. Tính `bracketSize = 2^k >= N`, dựng cây nhị phân ngược từ Chung kết về Vòng 1 với `NextMatchId` & `NextSlot` (`1` hoặc `2`).<br>3. Xếp cặp Vòng 1 theo chuẩn seeding (`1 vs N`, `2 vs N-1`,...), tự động xử thắng `BYE` đẩy thẳng lên Vòng 2.<br>4. Phát SignalR `BracketUpdated`. |
| **F7.4** | Nhập tỉ số từng Set & Tự động thăng hạng (`Live Bracket`) | Admin, Staff | Trọng tài nhập điểm Set (`1`, `2`, `3`) kèm `ExpectedVersion` (Optimistic Concurrency chống ghi đè). Luật set: tối thiểu 21 điểm, cách biệt >= 2 hoặc chạm trần 30 (`30-29`). Khi 1 đội thắng đủ 2 set (Best-of-3): chốt `WinnerTeamId`, cập nhật `ScoreSummary`, tự động điền đội thắng vào `NextMatchId` (hoặc trao cúp Vô địch ở Chung kết) và phát SignalR `BracketUpdated`. |

#### Full Flow: Giải đấu End-to-End & Live Bracket Real-time
```mermaid
sequenceDiagram
    actor Admin as Admin / Trọng tài
    actor Player as Người chơi / Khán giả
    participant API as Tournament & Payment API
    participant VNP as VNPay Sandbox
    participant Hub as SignalR TournamentHub

    Admin->>API: 1. POST /api/tournaments (Mở giải OpenReg, MaxTeams=8)
    Player->>API: 2. POST /api/tournaments/{id}/teams (Đăng ký đội + SĐT đồng đội)
    API-->>Player: Đội ở trạng thái PendingPayment
    Player->>API: 3. POST /api/payment/tournaments/{id}/teams/{teamId}/vnpay
    Player->>VNP: Thanh toán lệ phí giải
    VNP->>API: GET /api/payment/vnpay/ipn (vnp_TxnRef=TN...)
    API-->>Player: Team Status = Confirmed
    Admin->>API: 4. POST /api/tournaments/{id}/bracket (Sinh nhánh đấu nhị phân + Seeding + BYE)
    API->>Hub: Broadcast BracketUpdated
    Player->>Hub: JoinTournamentGroup(tournamentId) (Xem Live Bracket)
    Admin->>API: 5. PUT .../matches/{matchId}/sets/{setNumber} (ExpectedVersion + Điểm Set)
    API->>API: Kiểm tra luật 21 điểm -> Thắng 2 set -> Đẩy đội thắng lên NextMatchId
    API->>Hub: Broadcast BracketUpdated (Mọi màn hình tự cập nhật tức thì)
```

---

### 4.8. Phân hệ 8: Khuyến mãi, Loyalty, CRM & Thông báo

| Mã | Tên chức năng | Mô tả & Luồng xử lý |
| :--- | :--- | :--- |
| **F8.1** | Quản lý Khuyến mãi (`Promotions`) | Admin tạo mã giảm giá (`%` hoặc số tiền cố định), đơn tối thiểu, giảm tối đa, thời gian áp dụng và giới hạn lượt dùng. |
| **F8.2** | Ví Voucher & Tích điểm Loyalty | Người chơi xem danh sách Voucher khả dụng (`VouchersPage`), dùng khi đặt sân; nhận điểm `LoyaltyPoints` sau mỗi đơn POS/VNPay/Check-out và tự động xét nâng hạng (`Bronze -> Silver -> Gold -> Platinum`). |
| **F8.3** | Thông báo Real-time (`Notifications`) | Quản lý mẫu thông báo (`NotificationTemplates`), gửi thông báo hàng loạt (`AdminNotifications`), nhận thông báo tức thì qua `NotificationHub` và đánh dấu đã đọc. |

---

### 4.9. Phân hệ 9: Báo cáo Doanh thu, Lấp đầy sân & Quản trị hệ thống

| Mã | Tên chức năng | Tác nhân | Đầu vào & Đầu ra |
| :--- | :--- | :--- | :--- |
| **F9.1** | Báo cáo Doanh thu đa nguồn (`GET /api/reports/revenue`) | Admin, Staff | Lọc theo `facilityId`, `sportId`, `from`–`to`, `onlyPeakHours`. Trả về tổng doanh thu tách theo **Đặt sân + Giải đấu + Social**, so sánh **Giờ vàng vs Giờ thường**, chi tiết theo từng ngày, cơ sở, môn thể thao và khung giờ. |
| **F9.2** | Báo cáo Tỷ lệ lấp đầy sân (`GET /api/reports/occupancy`) | Admin, Staff | Tính `%` lấp đầy tổng thể, `%` giờ vàng vs giờ thường, chi tiết từng sân (`CourtBreakdown`), từng cơ sở, từng môn và từng khung giờ (`HourlyBreakdown`). |
| **F9.3** | Admin Dashboard Analytics (`GET /api/reports/analytics`) | Admin, Staff | API tổng hợp phục vụ vẽ biểu đồ tương tác bằng thư viện **Recharts** trên `ReportsPage` (Biểu đồ cột, đường, tròn đa chiều). |
| **F9.4** | Cấu hình Hệ thống & Audit Logs | Admin | Quản lý tham số `SystemSettings` và tra cứu nhật ký kiểm toán `SystemAuditLogs` (ai thao tác gì, thời điểm, dữ liệu thay đổi). |

---

## 5. Yêu cầu phi chức năng (NFR)

1. **Tính toàn vẹn dữ liệu & Concurrency:**
   - Giao dịch giữ chỗ `HoldSlot`, bán sân `POS` và thanh toán VNPay bắt buộc dùng `IsolationLevel.Serializable`.
   - Cập nhật tỉ số nhánh đấu bắt buộc kiểm tra `ExpectedVersion` (Optimistic Concurrency).
2. **Bảo mật:**
   - Xác thực JWT Bearer (`Issuer`, `Audience`, `Secret`, `ExpiryMinutes`), phân quyền `Role` + `StaffPermissionOverride` theo `FacilityId`.
   - Giao dịch VNPay kiểm tra chữ ký `HMAC-SHA512` trên cả IPN và Return URL.
3. **Hiệu năng & Chuẩn hóa:**
   - Truy vấn đọc sử dụng `.AsNoTracking()`.
   - Phản hồi chuẩn `BaseResponse<T>`, xử lý ngoại lệ tập trung ánh xạ đúng mã HTTP (`400`, `401`, `403`, `404`, `409`).

---

## 6. Hệ thống Tác vụ nền (Background Jobs) & SignalR Hubs

### 6.1. Background Jobs (`IHostedService`)
| Job | Cơ chế hoạt động |
| :--- | :--- |
| `HoldSlotExpiryJob` | Quét định kỳ đơn `Held` quá 10 phút chưa thanh toán ➔ Hủy đơn & phát SignalR `SlotReleased`. |
| `SocialTicketHoldExpiryJob` | Quét vé Social giữ chỗ quá hạn chưa thanh toán ➔ Hủy vé & mở lại slot người chơi. |
| `NoShowScannerJob` | Quét các đơn quá giờ nhận sân mà chưa Check-in để xử lý No-Show tự động. |
| `BirthdayVoucherJob` | Quét thành viên có sinh nhật trong ngày/tháng để tặng Voucher chúc mừng. |
| `WinBackVoucherJob` | Quét khách hàng lâu ngày không phát sinh giao dịch để gửi Voucher kích cầu quay lại. |

### 6.2. SignalR Real-time Hubs
| Hub | Endpoint | Sự kiện phát sóng |
| :--- | :--- | :--- |
| `CourtStatusHub` | `/hubs/court-status` | `SlotHeld`, `SlotBooked`, `SlotReleased` |
| `TournamentHub` | `/hubs/tournament` | `BracketUpdated` (nhóm `tournament-{id}`) |
| `NotificationHub` | `/hubs/notifications` | Đẩy thông báo cá nhân tức thì tới người dùng |

---

## 7. Danh mục Màn hình Giao diện Frontend

- **Xác thực (`auth/`):** `LoginPage`, `RegisterPage`, `ForgotPasswordPage`
- **Người chơi & Công khai (`user/`):** `HomePage`, `PlayerHomePage`, `PublicFacilitiesPage`, `BookingPage`, `MyBookingsPage`, `ProfilePage`, `ChangePasswordPage`, `VouchersPage`, `SocialSessionsPage`, `SocialSessionDetailPage`, `SocialTicketsPage`, `PlayerRatingPage`, `PlayerSkillsPage`, `TournamentsPage`, `TournamentHubPage`, `MyTournamentsPage`, `TournamentTeamPayment`
- **Quản trị & Lễ tân (`admin/`):** `AdminHomePage`, `StaffHomePage`, `PosPage`, `ReceptionPage`, `StaffSchedulePage`, `FacilitiesPage`, `SportsPage`, `CourtsPage`, `MaintenancePage`, `PricingPage`, `SocialManagePage`, `AdminTournamentsPage`, `PromotionsPage`, `NotificationTemplatesPage`, `PlayerManagementPage`, `StaffManagementPage`, `ReportsPage`, `SystemSettingsPage`, `AuditLogsPage`
