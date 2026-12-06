# TÀI LIỆU ĐẶC TẢ CHI TIẾT API HỆ THỐNG SPORTHUB
**Phạm vi Use Cases:** `[UC10, UC11, UC18, UC19, UC20, UC21, UC26, UC28]`  
**Công nghệ Backend:** .NET 10 Web API, Entity Framework Core, SignalR Real-time Hubs  
**Công nghệ Frontend:** React 18, TypeScript, Recharts, SignalR Client  

---

## MỤC LỤC
1. [Quy Chuẩn Chung (Wrapper Response, Xác Thực & Mã Lỗi)](#1-quy-chuẩn-chung-wrapper-response-xác-thực--mã-lỗi)
2. [Phân Hệ 1: Khởi Tạo Giải Đấu & Đăng Ký Đội / VĐV (`[UC18, UC19]`)](#2-phân-hệ-1-khởi-tạo-giải-đấu--đăng-ký-đội--vđv-uc18-uc19)
3. [Phân Hệ 2: Sinh Nhánh Đấu Nhị Phân, Nhập Tỉ Số & SignalR Live Bracket (`[UC20, UC21]`)](#3-phân-hệ-2-sinh-nhánh-đấu-nhị-phân-nhập-tỉ-số--signalr-live-bracket-uc20-uc21)
4. [Phân Hệ 3: Bán Sân Tại Quầy POS & Lịch Sử Check-in POS (`[UC10, UC11]`)](#4-phân-hệ-3-bán-sân-tại-quầy-pos--lịch-sử-check-in-pos-uc10-uc11)
5. [Phân Hệ 4: Lễ Tân Check-in, Quản Lý Hồ Sơ Đơn & Check-out Trả Sân (`[UC11]`)](#5-phân-hệ-4-lễ-tân-check-in-quản-lý-hồ-sơ-đơn--check-out-trả-sân-uc11)
6. [Phân Hệ 5: Giao Dịch Thanh Toán Đa Phân Hệ (`PaymentTransactions` - `[UC28]`)](#6-phân-hệ-5-giao-dịch-thanh-toán-đa-phân-hệ-paymenttransactions---uc28)
7. [Phân Hệ 6: Thống Kê Doanh Thu & Tỷ Lệ Lấp Đầy Sân (`[UC26]`)](#7-phân-hệ-6-thống-kê-doanh-thu--tỷ-lệ-lấp-đầy-sân-uc26)
8. [Kịch Bản Kiểm Thử End-to-End Toàn Luồng (`[UC10 -> UC28]`)](#8-kịch-bản-kiểm-thử-end-to-end-toàn-luồng-uc10---uc28)

---

## 1. Quy Chuẩn Chung (Wrapper Response, Xác Thực & Mã Lỗi)

### 1.1. Header Xác Thực (JWT Bearer)
Các API yêu cầu đăng nhập cần truyền kèm JWT Token trong Header:
```http
Authorization: Bearer <access_token>
Content-Type: application/json
```

### 1.2. Cấu Trúc Phản Hồi Chuẩn (`BaseResponse<T>`)
Tất cả các REST API (trừ Webhook IPN và Redirect của VNPay) đều trả về JSON bọc trong `BaseResponse<T>`:

- **Khi thành công (`200 OK` hoặc `201 Created`):**
```json
{
  "success": true,
  "message": "Thao tác thành công",
  "data": { ... },
  "errors": null
}
```

- **Khi xảy ra lỗi (`400`, `401`, `403`, `404`, `409`):**
```json
{
  "success": false,
  "message": "Mô tả lỗi chi tiết",
  "data": null,
  "errors": [
    "Chi tiết lỗi validation (nếu có)"
  ]
}
```

### 1.3. Bảng Mã Trạng Thái HTTP
| HTTP Status | Exception Tương Ứng | Ý Nghĩa |
| :--- | :--- | :--- |
| `200 OK` | - | Truy vấn hoặc cập nhật dữ liệu thành công |
| `201 Created` | - | Khởi tạo bản ghi mới thành công |
| `400 Bad Request` | `ValidationException` / `DomainException` | Dữ liệu đầu vào không hợp lệ hoặc vi phạm quy tắc nghiệp vụ |
| `401 Unauthorized` | - | Chưa đăng nhập hoặc JWT Token hết hạn |
| `403 Forbidden` | `ForbiddenException` | Không đủ quyền truy cập (`Role` hoặc khác cơ sở được phân công) |
| `404 Not Found` | `NotFoundException` | Không tìm thấy tài nguyên theo ID/Mã |
| `409 Conflict` | `ConflictException` | Xung đột dữ liệu (trùng lịch sân, trùng tên đội, sai `ExpectedVersion` khi nhập tỉ số, v.v.) |

---

## 2. Phân Hệ 1: Khởi Tạo Giải Đấu & Đăng Ký Đội / VĐV (`[UC18, UC19]`)
- **Controller:** `backend/src/SportHub.API/Controllers/TournamentController.cs`
- **Base Route:** `/api/tournaments`

---

### 2.1. Lấy danh sách giải đấu
- **Method & Endpoint:** `GET /api/tournaments`
- **Phân quyền:** `[AllowAnonymous]` (Công khai)
- **Query Parameters (Nhận vào):**

| Tham số | Kiểu dữ liệu | Bắt buộc | Mô tả |
| :--- | :--- | :---: | :--- |
| `facilityId` | `int?` | Không | Lọc theo ID cơ sở tổ chức |
| `sportId` | `int?` | Không | Lọc theo ID môn thể thao (`1`: Cầu lông, `2`: Pickleball, `3`: Tennis) |
| `status` | `string?` | Không | Lọc theo trạng thái giải: `OpenReg`, `Ongoing`, `Completed`, `Cancelled` |

- **Response (`200 OK` - `BaseResponse<List<TournamentDto>>`):**
```json
{
  "success": true,
  "message": null,
  "data": [
    {
      "id": 1,
      "facilityId": 1,
      "facilityName": "SportHub Quận 1",
      "sportId": 1,
      "sportName": "Cầu lông",
      "name": "Giải Cầu Lông SportHub Mở Rộng 2026",
      "tournamentType": "Knockout",
      "registrationDeadline": "2026-11-20T23:59:00",
      "startDate": "2026-11-22",
      "endDate": "2026-11-24",
      "maxTeams": 8,
      "registeredTeamsCount": 6,
      "entryFee": 300000.00,
      "prizeDescription": "Giải Nhất: 5.000.000đ + Cúp vàng; Giải Nhì: 2.000.000đ",
      "status": "OpenReg",
      "createdAt": "2026-11-01T08:00:00Z"
    }
  ],
  "errors": null
}
```

---

### 2.2. Xem chi tiết giải đấu, điều lệ, danh sách đội & trận đấu
- **Method & Endpoint:** `GET /api/tournaments/{id:int}`
- **Phân quyền:** `[AllowAnonymous]`
- **Route Parameters (Nhận vào):**
  - `id` (`int`, bắt buộc): ID giải đấu.
- **Response (`200 OK` - `BaseResponse<TournamentDetailDto>`):**
```json
{
  "success": true,
  "message": null,
  "data": {
    "id": 1,
    "facilityId": 1,
    "facilityName": "SportHub Quận 1",
    "facilityAddress": "123 Nguyễn Huệ, Quận 1, TP.HCM",
    "sportId": 1,
    "sportName": "Cầu lông",
    "name": "Giải Cầu Lông SportHub Mở Rộng 2026",
    "tournamentType": "Knockout",
    "registrationDeadline": "2026-11-20T23:59:00",
    "startDate": "2026-11-22",
    "endDate": "2026-11-24",
    "maxTeams": 8,
    "registeredTeamsCount": 2,
    "entryFee": 300000.00,
    "prizeDescription": "Giải Nhất: 5.000.000đ + Cúp vàng",
    "status": "OpenReg",
    "createdAt": "2026-11-01T08:00:00Z",
    "teams": [
      {
        "id": 10,
        "tournamentId": 1,
        "teamName": "CLB Cầu Lông Sài Gòn",
        "seedNumber": 1,
        "status": "Confirmed",
        "registrationDate": "2026-11-05T10:15:00Z",
        "athletes": [
          {
            "id": 21,
            "userId": 5,
            "fullName": "Nguyễn Văn A",
            "phoneNumber": "0901234567",
            "isCaptain": true,
            "skillRating": 3.75,
            "skillLevel": "Advanced"
          },
          {
            "id": 22,
            "userId": 8,
            "fullName": "Trần Văn B",
            "phoneNumber": "0907654321",
            "isCaptain": false,
            "skillRating": 3.50,
            "skillLevel": "Intermediate"
          }
        ]
      }
    ],
    "matches": [
      {
        "id": 101,
        "roundNumber": 1,
        "matchOrder": 1,
        "courtId": 1,
        "courtName": "Sân Cầu Lông 01",
        "scheduledStartTime": "2026-11-22T08:00:00",
        "team1Id": 10,
        "team1Name": "CLB Cầu Lông Sài Gòn",
        "team2Id": 11,
        "team2Name": "Đội Tia Chớp",
        "winnerTeamId": null,
        "scoreSummary": null,
        "status": "Scheduled"
      }
    ]
  },
  "errors": null
}
```

---

### 2.3. Lấy danh sách giải đấu của tôi (Người chơi đã đăng ký)
- **Method & Endpoint:** `GET /api/tournaments/mine`
- **Phân quyền:** `[Authorize]` (Người chơi đã đăng nhập)
- **Tham số nhận vào:** Không có (Lấy theo `CurrentUserId` trong JWT Token).
- **Response (`200 OK` - `BaseResponse<List<TournamentDetailDto>>`):** Trả về danh sách các giải đấu mà User hiện tại có tên trong bảng `TournamentAthletes` (kèm thông tin đội và trạng thái thanh toán).

---

### 2.4. Khởi tạo giải đấu mới (`[UC18]`)
- **Method & Endpoint:** `POST /api/tournaments`
- **Phân quyền:** `[Authorize(Roles = "ADMIN,STAFF")]`
- **Request Body (`CreateTournamentRequest`):**
```json
{
  "facilityId": 1,
  "sportId": 1,
  "name": "Giải Cầu Lông Đôi Nam SportHub Cup 2026",
  "tournamentType": "Knockout",
  "registrationDeadline": "2026-11-20T18:00:00",
  "startDate": "2026-11-22",
  "endDate": "2026-11-23",
  "maxTeams": 8,
  "entryFee": 300000,
  "prizeDescription": "Vô địch: 5.000.000đ + Cúp; Á quân: 2.000.000đ",
  "status": "OpenReg"
}
```
  - **Ràng buộc Validation:**
    - `maxTeams`: Phải là lũy thừa của 2 (`4`, `8`, `16`, `32`) và `>= 2`.
    - `tournamentType`: `"Knockout"`, `"RoundRobin"`, hoặc `"GroupPlayoff"`.
    - `startDate` <= `endDate`.
    - `entryFee` >= `0`.
- **Response (`201 Created` - `BaseResponse<TournamentDto>`):**
```json
{
  "success": true,
  "message": "Khởi tạo giải đấu thành công!",
  "data": {
    "id": 12,
    "facilityId": 1,
    "facilityName": "SportHub Quận 1",
    "sportId": 1,
    "sportName": "Cầu lông",
    "name": "Giải Cầu Lông Đôi Nam SportHub Cup 2026",
    "tournamentType": "Knockout",
    "registrationDeadline": "2026-11-20T18:00:00",
    "startDate": "2026-11-22",
    "endDate": "2026-11-23",
    "maxTeams": 8,
    "registeredTeamsCount": 0,
    "entryFee": 300000.00,
    "prizeDescription": "Vô địch: 5.000.000đ + Cúp; Á quân: 2.000.000đ",
    "status": "OpenReg",
    "createdAt": "2026-11-10T06:00:00Z"
  },
  "errors": null
}
```

---

### 2.5. Cập nhật trạng thái giải đấu (`[UC18]`)
- **Method & Endpoint:** `PUT /api/tournaments/{id:int}/status`
- **Phân quyền:** `[Authorize(Roles = "ADMIN,STAFF")]`
- **Route Parameters:** `id` (`int` - ID giải đấu)
- **Request Body (`UpdateTournamentStatusRequest`):**
```json
{
  "status": "Ongoing"
}
```
  - Giá trị hợp lệ của `status`: `"OpenReg"`, `"Ongoing"`, `"Completed"`, `"Cancelled"`.
- **Response (`200 OK` - `BaseResponse<TournamentDto>`):**
```json
{
  "success": true,
  "message": "Cập nhật trạng thái giải đấu thành công!",
  "data": { ... },
  "errors": null
}
```

---

### 2.6. Đăng ký Đội thi đấu & Vận động viên (`[UC19]`)
- **Method & Endpoint:** `POST /api/tournaments/{id:int}/teams`
- **Phân quyền:** `[Authorize]`
- **Route Parameters:** `id` (`int` - ID giải đấu)
- **Request Body (`RegisterTournamentTeamRequest`):**
```json
{
  "teamName": "Đội Phượng Hoàng Lửa",
  "memberPhones": [
    "0908889999"
  ],
  "memberUserIds": null,
  "memberNames": [
    "Lê Hoàng Nam"
  ]
}
```
  - **Logic xử lý nghiệp vụ:**
    - Người gọi API (`CurrentUserId`) mặc định được thêm vào bảng `TournamentAthletes` với `IsCaptain = true`.
    - Các thành viên cùng đội có thể truyền qua `memberPhones` (hệ thống tự động tra cứu User theo SĐT) hoặc `memberUserIds`.
    - Kiểm tra giải đấu còn mở đăng ký (`Status == OpenReg`), chưa quá hạn `RegistrationDeadline`, chưa vượt quá `MaxTeams`, tên đội không trùng lặp và VĐV chưa đăng ký ở đội khác trong cùng giải.
    - Nếu giải miễn phí (`EntryFee == 0`), trạng thái đội là `"Confirmed"`. Nếu giải có phí (`EntryFee > 0`), trạng thái đội là `"PendingPayment"` (chờ thanh toán qua VNPay ở Phân hệ 5).
- **Response (`201 Created` - `BaseResponse<TournamentTeamDto>`):**
```json
{
  "success": true,
  "message": "Đăng ký đội tham gia giải đấu thành công!",
  "data": {
    "id": 15,
    "tournamentId": 12,
    "teamName": "Đội Phượng Hoàng Lửa",
    "seedNumber": null,
    "status": "PendingPayment",
    "registrationDate": "2026-11-10T06:05:00Z",
    "athletes": [
      {
        "id": 30,
        "userId": 5,
        "fullName": "Nguyễn Văn A",
        "phoneNumber": "0901234567",
        "isCaptain": true,
        "skillRating": 3.75,
        "skillLevel": "Advanced"
      },
      {
        "id": 31,
        "userId": 9,
        "fullName": "Lê Hoàng Nam",
        "phoneNumber": "0908889999",
        "isCaptain": false,
        "skillRating": 3.20,
        "skillLevel": "Intermediate"
      }
    ]
  },
  "errors": null
}
```

---

## 3. Phân Hệ 2: Sinh Nhánh Đấu Nhị Phân, Nhập Tỉ Số & SignalR Live Bracket (`[UC20, UC21]`)
- **Controller:** `backend/src/SportHub.API/Controllers/TournamentBracketController.cs`
- **SignalR Hub:** `backend/src/SportHub.API/Hubs/TournamentHub.cs`
- **Base Route:** `/api/tournaments/{tournamentId:int}/bracket`

---

### 3.1. Xem Sơ đồ Nhánh đấu (Bracket View) (`[UC20]`)
- **Method & Endpoint:** `GET /api/tournaments/{tournamentId:int}/bracket`
- **Phân quyền:** `[AllowAnonymous]`
- **Route Parameters:** `tournamentId` (`int` - ID giải đấu)
- **Response (`200 OK` - `BaseResponse<TournamentBracketDto>`):**
```json
{
  "success": true,
  "message": null,
  "data": {
    "tournamentId": 1,
    "name": "Giải Cầu Lông SportHub Mở Rộng 2026",
    "tournamentType": "Knockout",
    "status": "Ongoing",
    "version": 1762754800123,
    "bestOf": 3,
    "championTeamId": null,
    "championTeamName": null,
    "matches": [
      {
        "id": 101,
        "roundNumber": 1,
        "matchOrder": 1,
        "team1Id": 10,
        "team1Name": "CLB Cầu Lông Sài Gòn",
        "team2Id": 11,
        "team2Name": "Đội Tia Chớp",
        "winnerTeamId": 10,
        "status": "Completed",
        "scoreSummary": "2-0 (21-15, 21-18)",
        "nextMatchId": 105,
        "nextSlot": 1,
        "sets": [
          { "setNumber": 1, "team1Points": 21, "team2Points": 15 },
          { "setNumber": 2, "team1Points": 21, "team2Points": 18 }
        ]
      },
      {
        "id": 105,
        "roundNumber": 2,
        "matchOrder": 1,
        "team1Id": 10,
        "team1Name": "CLB Cầu Lông Sài Gòn",
        "team2Id": null,
        "team2Name": null,
        "winnerTeamId": null,
        "status": "Scheduled",
        "scoreSummary": null,
        "nextMatchId": 107,
        "nextSlot": 1,
        "sets": []
      }
    ]
  },
  "errors": null
}
```

---

### 3.2. Thuật toán Tự động Sinh Nhánh Đấu Nhị Phân (`Binary Bracket Tree Generator`) (`[UC20]`)
- **Method & Endpoint:** `POST /api/tournaments/{tournamentId:int}/bracket`
- **Phân quyền:** `[Authorize(Roles = "ADMIN,STAFF")]`
- **Route Parameters:** `tournamentId` (`int` - ID giải đấu)
- **Request Body:** Không có (Empty body).
- **Thuật toán xử lý (`TournamentBracketService.GenerateAsync`):**
  1. Lấy danh sách các đội hợp lệ và tính điểm hạt giống trung bình dựa trên `NumericSkillRating` của các VĐV trong đội, đánh số hạt giống `SeedNumber` từ `1..N`.
  2. Tìm lũy thừa của 2 nhỏ nhất lớn hơn hoặc bằng số đội (`bracketSize = 4, 8, 16, 32`) và tính số vòng đấu `totalRounds = log2(bracketSize)`.
  3. Khởi tạo cây nhị phân ngược từ Chung kết (`Round = totalRounds`) về Vòng 1 (`Round = 1`), liên kết chặt chẽ từng trận vòng trước tới trận vòng sau thông qua `NextMatchId` và `NextSlot` (`1` hoặc `2`).
  4. Phân bổ cặp đấu Vòng 1 theo chuẩn Seeding quốc tế (`1 vs N`, `2 vs N-1`,...) và tự động xử lý `BYE` (nếu số đội lẻ hoặc chưa đủ `2^k`, đội gặp `BYE` được xử thắng tự động `Status = Bye` và đẩy thẳng lên vòng 2).
  5. Phát sóng sự kiện SignalR `BracketUpdated` tới toàn bộ người xem trong phòng giải đấu.
- **Response (`200 OK` - `BaseResponse<TournamentBracketDto>`):**
```json
{
  "success": true,
  "message": "Đã sinh nhánh đấu nhị phân thành công.",
  "data": { ... },
  "errors": null
}
```

---

### 3.3. Trọng tài / Staff Nhập Tỉ Số Từng Set & Tự Động Đưa Đội Thắng Lên Vòng Tiếp Theo (`[UC20, UC21]`)
- **Method & Endpoint:** `PUT /api/tournaments/{tournamentId:int}/bracket/matches/{matchId:int}/sets/{setNumber:int}`
- **Phân quyền:** `[Authorize(Roles = "ADMIN,STAFF")]`
- **Route Parameters (Nhận vào):**
  - `tournamentId` (`int`): ID giải đấu
  - `matchId` (`int`): ID trận đấu (`TournamentMatch.Id`)
  - `setNumber` (`int`): Thứ tự set đấu (`1`, `2`, hoặc `3`)
- **Request Body (`RecordTournamentSetRequest`):**
```json
{
  "team1Points": 21,
  "team2Points": 18,
  "expectedVersion": 1762754800123
}
```
  - **Ràng buộc Luật Thi Đấu & Chống Ghi Đè (Optimistic Concurrency):**
    - `expectedVersion`: Phải khớp với `version` hiện tại của nhánh đấu. Nếu 2 trọng tài nhập cùng lúc lệch `version`, trả về `409 Conflict`.
    - Luật điểm từng set: Điểm thắng tối thiểu là `21`, phải cách biệt ít nhất `2` điểm (ví dụ `21-19`, `22-20`), hoặc chạm điểm trần tối đa `30` (`30-29`).
    - Thể thức `Best-of-3`: Phải nhập tuần tự từ Set 1 -> Set 2 -> Set 3. Khi một đội thắng đủ `2` set:
      1. Trận đấu chuyển sang `Status = Completed`, gán `WinnerTeamId` và cập nhật `ScoreSummary` (VD: `"2-1 (21-18, 17-21, 21-15)"`).
      2. Nếu trận đấu có `NextMatchId`: Tự động điền `WinnerTeamId` vào `Team1Id` (nếu `NextSlot == 1`) hoặc `Team2Id` (nếu `NextSlot == 2`) của trận vòng tiếp theo.
      3. Nếu là trận Chung kết (`NextMatchId == null`): Tự động chuyển trạng thái giải đấu sang `Status = Completed` và vinh danh nhà vô địch (`ChampionTeamId`, `ChampionTeamName`).
      4. Phát sóng ngay lập tức toàn bộ `TournamentBracketDto` mới qua SignalR `TournamentHub` (`BracketUpdated`).
- **Response (`200 OK` - `BaseResponse<TournamentBracketDto>`):**
```json
{
  "success": true,
  "message": "Đã cập nhật tỉ số set đấu.",
  "data": { ... },
  "errors": null
}
```

---

### 3.4. SignalR Real-time Hub: `TournamentHub` (`[UC21]`)
- **WebSocket Endpoint:** `/hubs/tournament`
- **Methods Client gửi lên Server:**
  - `JoinTournamentGroup(int tournamentId)`: Tham gia nhóm nhận cập nhật trực tiếp của giải đấu `tournament-{tournamentId}`.
  - `LeaveTournamentGroup(int tournamentId)`: Rời nhóm giải đấu.
- **Sự kiện Server phát sóng xuống Client:**
  - **Event Name:** `BracketUpdated`
  - **Payload:** Đối tượng `TournamentBracketDto` đầy đủ (chứa `version` mới, tỉ số các set vừa nhập, trạng thái trận đấu và đội được đẩy lên vòng tiếp theo).

---

## 4. Phân Hệ 3: Bán Sân Tại Quầy POS & Lịch Sử Check-in POS (`[UC10, UC11]`)
- **Controller:** `backend/src/SportHub.API/Controllers/PosController.cs`
- **Base Route:** `/api/pos`
- **Phân quyền:** `[Authorize(Roles = "STAFF,ADMIN")]`

---

### 4.1. Tìm kiếm khách thành viên theo SĐT hoặc Tên tại quầy POS (`[UC10]`)
- **Method & Endpoint:** `GET /api/pos/customers`
- **Query Parameters (Nhận vào):**
  - `keyword` (`string`, bắt buộc): Số điện thoại hoặc họ tên khách hàng (tối thiểu 2 ký tự).
- **Response (`200 OK` - `BaseResponse<List<PosCustomerDto>>`):**
```json
{
  "success": true,
  "message": null,
  "data": [
    {
      "userId": 5,
      "fullName": "Nguyễn Văn A",
      "phoneNumber": "0901234567",
      "currentTier": "Gold",
      "loyaltyPoints": 450,
      "reputationScore": 100
    }
  ],
  "errors": null
}
```

---

### 4.2. Bán sân nhanh tại quầy POS (Khách vãng lai hoặc Thành viên) (`[UC10]`)
- **Method & Endpoint:** `POST /api/pos/bookings`
- **Request Body (`PosBookingRequest`):**
```json
{
  "courtId": 1,
  "playDate": "2026-11-10",
  "timeSlotIds": [5, 6],
  "guestName": "Nguyễn Văn A",
  "guestPhone": "0901234567",
  "paymentMethodId": 1,
  "customerUserId": 5
}
```
  - **Mô tả trường dữ liệu:**
    - `courtId` (`int`): ID sân thể thao.
    - `playDate` (`DateOnly` - `"YYYY-MM-DD"`): Ngày chơi.
    - `timeSlotIds` (`List<int>`): Danh sách ID khung giờ cần đặt.
    - `guestName`, `guestPhone` (`string`): Tên và SĐT người nhận sân.
    - `paymentMethodId` (`int`): Phương thức thanh toán tại quầy (`1`: Tiền mặt, `2`: Chuyển khoản/QR, v.v.).
    - `customerUserId` (`int?`, tùy chọn): Nếu Lễ tân chọn khách thành viên từ kết quả tìm kiếm SĐT, truyền `userId` vào đây. Hệ thống sẽ:
      1. Gắn `Booking.UserId = customerUserId` để lưu vào lịch sử đặt sân của khách.
      2. Tự động cộng điểm tích lũy (`1 điểm / 10.000đ`) vào `LoyaltyPoints`, ghi log `LoyaltyHistories` và nâng hạng thẻ (`Bronze -> Silver -> Gold -> Platinum`) nếu đủ điều kiện.
      3. Tạo giao dịch `PaymentTransactions` (`Status = Confirmed`, `TransactionType = FullPayment`) và phát sóng SignalR `CourtStatusHub` (`SlotBooked`) để khóa ô sân theo thời gian thực.
- **Response (`201 Created` - `BaseResponse<PosBookingResponse>`):**
```json
{
  "success": true,
  "message": "Đặt sân thành công! Mã đơn: POS-20261110-AB12",
  "data": {
    "bookingId": 88,
    "bookingCode": "POS-20261110-AB12",
    "totalAmount": 240000.00
  },
  "errors": null
}
```

---

### 4.3. Ghi nhận lịch sử Check-in tại quầy POS (`[UC11]`)
- **Method & Endpoint:** `POST /api/pos/check-ins`
- **Request Body (`CheckInRequest`):**
```json
{
  "bookingDetailId": 142,
  "channel": "Manual"
}
```
  - `channel`: `"Phone"`, `"QRCode"`, hoặc `"Manual"`.
- **Response (`200 OK` - `BaseResponse`):**
```json
{
  "success": true,
  "message": "Check-in tại quầy POS thành công!",
  "errors": null
}
```

---

### 4.4. Lấy danh sách lịch sử Check-in tại quầy POS (`[UC11]`)
- **Method & Endpoint:** `GET /api/pos/check-ins`
- **Query Parameters (Nhận vào):**
  - `facilityId` (`int`, bắt buộc): ID cơ sở.
  - `date` (`DateOnly?`, tùy chọn): Ngày tra cứu (`YYYY-MM-DD`, mặc định là hôm nay).
- **Response (`200 OK` - `BaseResponse<List<CheckInHistoryItemDto>>`):**
```json
{
  "success": true,
  "message": null,
  "data": [
    {
      "checkInLogId": 19,
      "bookingDetailId": 142,
      "bookingId": 88,
      "bookingCode": "POS-20261110-AB12",
      "customerName": "Nguyễn Văn A",
      "phone": "0901234567",
      "courtName": "Sân Cầu Lông 01",
      "playDate": "2026-11-10",
      "startTime": "18:00:00",
      "endTime": "19:00:00",
      "channel": "Manual",
      "checkInAt": "2026-11-10T17:52:10Z",
      "staffName": "Lễ Tân Minh Anh",
      "bookingStatus": "Confirmed"
    }
  ],
  "errors": null
}
```

---

## 5. Phân Hệ 4: Lễ Tân Check-in, Quản Lý Hồ Sơ Đơn & Check-out Trả Sân (`[UC11]`)
- **Controller:** `backend/src/SportHub.API/Controllers/CheckInController.cs`
- **Base Route:** `/api/checkin`
- **Phân quyền:** `[Authorize(Roles = "STAFF,ADMIN")]`

---

### 5.1. Tra cứu đơn đặt sân hôm nay theo Mã đơn / Tên / SĐT
- **Method & Endpoint:** `GET /api/checkin/lookup?keyword={keyword}`
- **Query Parameters:** `keyword` (`string`, bắt buộc).
- **Response (`200 OK` - `BaseResponse<List<CheckInItem>>`):**
```json
{
  "success": true,
  "message": null,
  "data": [
    {
      "bookingDetailId": 142,
      "bookingId": 88,
      "bookingCode": "POS-20261110-AB12",
      "customerName": "Nguyễn Văn A",
      "phone": "0901234567",
      "courtName": "Sân Cầu Lông 01",
      "startTime": "18:00:00",
      "endTime": "19:00:00",
      "bookingStatus": "Confirmed",
      "checkedIn": true,
      "checkedInAt": "2026-11-10T17:52:10Z"
    }
  ],
  "errors": null
}
```

---

### 5.2. Danh sách toàn bộ ca đặt sân hôm nay của cơ sở
- **Method & Endpoint:** `GET /api/checkin/today?facilityId={facilityId}`
- **Query Parameters:** `facilityId` (`int`, bắt buộc).
- **Response (`200 OK` - `BaseResponse<List<CheckInItem>>`):** Trả về danh sách `CheckInItem` như mục 5.1.

---

### 5.3. Lịch sử Check-in đã ghi nhận tại cơ sở
- **Method & Endpoint:** `GET /api/checkin/history?facilityId={facilityId}&date={date}`
- **Query Parameters:** `facilityId` (`int`, bắt buộc), `date` (`DateOnly?`, tùy chọn).
- **Response (`200 OK` - `BaseResponse<List<CheckInHistoryItemDto>>`):** Trả về danh sách `CheckInHistoryItemDto` như mục 4.4.

---

### 5.4. Check-in lẻ một khung giờ
- **Method & Endpoint:** `POST /api/checkin`
- **Request Body (`CheckInRequest`):**
```json
{
  "bookingDetailId": 142,
  "channel": "Manual"
}
```
- **Response (`200 OK` - `BaseResponse`):** `"Check-in thành công!"`

---

### 5.5. Xem hồ sơ chi tiết đơn đặt sân tại quầy Lễ tân
- **Method & Endpoint:** `GET /api/checkin/bookings/{bookingId:int}`
- **Route Parameters:** `bookingId` (`int`, bắt buộc).
- **Response (`200 OK` - `BaseResponse<ReceptionBookingDetailDto>`):**
```json
{
  "success": true,
  "message": null,
  "data": {
    "bookingId": 88,
    "bookingCode": "POS-20261110-AB12",
    "bookingStatus": "Confirmed",
    "createdAt": "2026-11-10T10:00:00Z",
    "updatedAt": "2026-11-10T17:52:10Z",
    "holdExpiresAt": null,
    "facilityId": 1,
    "facilityName": "SportHub Quận 1",
    "customerType": "Member",
    "customerName": "Nguyễn Văn A",
    "customerPhone": "0901234567",
    "customerEmail": "nguyenvana@gmail.com",
    "createdByStaffName": "Lễ Tân Minh Anh",
    "totalAmount": 240000.00,
    "discountAmount": 0.00,
    "finalAmount": 240000.00,
    "paidAmount": 240000.00,
    "remainingAmount": 0.00,
    "totalSlots": 2,
    "checkedInSlots": 1,
    "playerProfile": {
      "userId": 5,
      "fullName": "Nguyễn Văn A",
      "email": "nguyenvana@gmail.com",
      "phoneNumber": "0901234567",
      "reputationScore": 100,
      "skillLevel": "Advanced",
      "numericSkillRating": 3.75,
      "totalMatchesPlayed": 12,
      "totalNoShows": 0,
      "loyaltyPoints": 474,
      "currentTier": "Gold"
    },
    "slots": [
      {
        "bookingDetailId": 142,
        "courtId": 1,
        "courtName": "Sân Cầu Lông 01",
        "sportName": "Cầu lông",
        "playDate": "2026-11-10",
        "startTime": "18:00:00",
        "endTime": "19:00:00",
        "slotPrice": 120000.00,
        "checkedIn": true,
        "checkInLogId": 19,
        "checkInAt": "2026-11-10T17:52:10Z",
        "checkInChannel": "Manual",
        "checkedInByStaffName": "Lễ Tân Minh Anh"
      }
    ],
    "payments": [
      {
        "transactionId": 65,
        "methodName": "Tiền mặt (POS)",
        "transactionType": "FullPayment",
        "amount": 240000.00,
        "status": "Confirmed",
        "referenceCode": "POS-88-1762750000",
        "createdAt": "2026-11-10T10:00:00Z",
        "processedAt": "2026-11-10T10:00:00Z",
        "verifiedByStaffName": "Lễ Tân Minh Anh"
      }
    ],
    "cancelReason": null,
    "cancelledAt": null,
    "refundAmount": null,
    "loyaltyPointsEarned": 24,
    "reputationDeltaApplied": 0
  },
  "errors": null
}
```

---

### 5.6. Check-in tất cả khung giờ còn lại của đơn
- **Method & Endpoint:** `POST /api/checkin/bookings/{bookingId:int}/check-in-all`
- **Request Body (`CheckInAllSlotsRequest`):**
```json
{
  "channel": "Manual"
}
```
- **Response (`200 OK` - `BaseResponse<ReceptionBookingDetailDto>`):** Trả về hồ sơ đơn `ReceptionBookingDetailDto` sau khi toàn bộ các ca đã được Check-in.

---

### 5.7. Hoàn tác (Undo) Check-in của một khung giờ
- **Method & Endpoint:** `DELETE /api/checkin/details/{bookingDetailId:int}`
- **Route Parameters:** `bookingDetailId` (`int`).
- **Response (`200 OK` - `BaseResponse<ReceptionBookingDetailDto>`):** Xóa bản ghi `CheckInLog` của ca đó và trả về `ReceptionBookingDetailDto` cập nhật.

---

### 5.8. Thu tiền tại quầy cho đơn đặt sân
- **Method & Endpoint:** `POST /api/checkin/bookings/{bookingId:int}/collect-payment`
- **Request Body (`CollectBookingPaymentRequest`):**
```json
{
  "paymentMethodId": 1,
  "amount": 240000,
  "referenceCode": "CASH-COUNTER-01"
}
```
- **Response (`200 OK` - `BaseResponse<ReceptionBookingDetailDto>`):** Ghi nhận giao dịch vào `PaymentTransactions`, chuyển đơn từ `Held` sang `Confirmed` (nếu đang giữ chỗ) và trả về `ReceptionBookingDetailDto`.

---

### 5.9. Check-out trả sân, hoàn tất đơn & cộng điểm thưởng / uy tín
- **Method & Endpoint:** `POST /api/checkin/bookings/{bookingId:int}/checkout`
- **Request Body (`CheckoutBookingRequest`):**
```json
{
  "paymentMethodId": 1,
  "note": "Khách trả sân đúng giờ"
}
```
  - **Logic xử lý:**
    - Tự động Check-in các ca còn sót của đơn.
    - Nếu đơn còn số tiền chưa thanh toán (`remainingAmount > 0`) và có truyền `paymentMethodId`, tự động tạo giao dịch thu đủ số tiền còn thiếu.
    - Chuyển trạng thái đơn sang `BookingStatus = Completed`.
    - Cộng điểm tích lũy (`1 điểm / 10.000đ`) nếu chưa cộng và cộng `+2` điểm uy tín (`ReputationScore`, tối đa `100`) cho khách thành viên.
- **Response (`200 OK` - `BaseResponse<ReceptionBookingDetailDto>`):** Trả về `ReceptionBookingDetailDto` với `bookingStatus = "Completed"`.

---

### 5.10. Đánh dấu khách vắng mặt (No-Show), trừ điểm uy tín & giải phóng sân
- **Method & Endpoint:** `POST /api/checkin/bookings/{bookingId:int}/no-show`
- **Request Body (`MarkNoShowRequest`):**
```json
{
  "note": "Quá 30 phút khách không đến nhận sân"
}
```
  - **Logic xử lý:** Chuyển đơn sang `NoShow`, tăng `TotalNoShows`, trừ `-10` điểm uy tín (`ReputationScore`) của khách, và phát sóng SignalR `SlotReleased` để mở lại sân trống.
- **Response (`200 OK` - `BaseResponse<ReceptionBookingDetailDto>`):** Trả về `ReceptionBookingDetailDto` với `bookingStatus = "NoShow"`.

---

### 5.11. Hủy đơn trực tiếp tại quầy Lễ tân
- **Method & Endpoint:** `POST /api/checkin/bookings/{bookingId:int}/cancel`
- **Request Body (`ReceptionCancelBookingRequest`):**
```json
{
  "reason": "Khách báo đổi lịch tại quầy"
}
```
- **Response (`200 OK` - `BaseResponse<ReceptionBookingDetailDto>`):** Chuyển đơn sang `Cancelled`, giải phóng ô sân qua SignalR và trả về `ReceptionBookingDetailDto`.

---

### 5.12. Cập nhật thông tin người nhận sân (Tên / SĐT)
- **Method & Endpoint:** `PUT /api/checkin/bookings/{bookingId:int}/customer`
- **Request Body (`UpdateGuestInfoRequest`):**
```json
{
  "guestName": "Trần Minh Quân",
  "guestPhone": "0912345678"
}
```
- **Response (`200 OK` - `BaseResponse<ReceptionBookingDetailDto>`):** Cập nhật `GuestName`, `GuestPhone` trên đơn và trả về `ReceptionBookingDetailDto`.

---

## 6. Phân Hệ 5: Giao Dịch Thanh Toán Đa Phân Hệ (`PaymentTransactions` - `[UC28]`)
- **Controller:** `backend/src/SportHub.API/Controllers/PaymentController.cs`
- **Base Route:** `/api/payment`
- **Bảng CSDL:** `PaymentTransactions` lưu trữ đồng nhất giao dịch cho:
  1. **Đặt sân (`BookingId`)**: Mã tham chiếu bắt đầu bằng `SH...` (VNPay Sandbox) hoặc `POS-...` (Tại quầy).
  2. **Lệ phí Giải đấu (`TournamentTeamId`)**: Mã tham chiếu bắt đầu bằng `TN...` (VNPay Sandbox).
  3. **Vé giao lưu Social (`SocialSessionId` / `SocialParticipant`)**: Ghi nhận số tiền đóng góp giao lưu (`SocialFee`).

---

### 6.1. Tạo liên kết thanh toán VNPay cho Đơn Đặt Sân (`Booking`)
- **Method & Endpoint:** `POST /api/payment/bookings/{bookingId:int}/vnpay`
- **Phân quyền:** `[Authorize]`
- **Route Parameters:** `bookingId` (`int` - ID đơn đặt sân đang ở trạng thái `Held`).
- **Response (`200 OK` - `BaseResponse<VnPayPaymentLinkResponse>`):**
```json
{
  "success": true,
  "message": "Đã tạo liên kết thanh toán VNPay.",
  "data": {
    "bookingId": 90,
    "bookingCode": "BK-20261110-90",
    "paymentUrl": "https://sandbox.vnpayment.vn/paymentv2/vpcpay.html?vnp_Amount=24000000&vnp_Command=pay&vnp_TxnRef=SH8a9b...",
    "holdExpiresAt": "2026-11-10T06:20:00Z"
  },
  "errors": null
}
```

---

### 6.2. Kiểm tra trạng thái thanh toán của Đơn Đặt Sân
- **Method & Endpoint:** `GET /api/payment/bookings/{bookingId:int}/status`
- **Phân quyền:** `[Authorize]`
- **Route Parameters:** `bookingId` (`int`).
- **Response (`200 OK` - `BaseResponse<BookingPaymentStatusResponse>`):**
```json
{
  "success": true,
  "message": null,
  "data": {
    "bookingId": 90,
    "bookingCode": "BK-20261110-90",
    "bookingStatus": "Confirmed",
    "paymentStatus": "Confirmed",
    "amount": 240000.00,
    "referenceCode": "SH8a9b1c2d3e4f5a6b7c8d9e0f",
    "paymentUrl": "https://sandbox.vnpayment.vn/...",
    "holdExpiresAt": "2026-11-10T06:20:00Z",
    "processedAt": "2026-11-10T06:12:45Z",
    "refundAmount": null,
    "refundStatus": null
  },
  "errors": null
}
```

---

### 6.3. Tạo liên kết thanh toán VNPay cho Lệ Phí Giải Đấu (`TournamentFee`)
- **Method & Endpoint:** `POST /api/payment/tournaments/{tournamentId:int}/teams/{teamId:int}/vnpay`
- **Phân quyền:** `[Authorize]`
- **Route Parameters:**
  - `tournamentId` (`int`): ID giải đấu
  - `teamId` (`int`): ID đội đăng ký (`TournamentTeam.Id`)
- **Response (`200 OK` - `BaseResponse<TournamentVnPayPaymentLinkResponse>`):**
```json
{
  "success": true,
  "message": null,
  "data": {
    "teamId": 15,
    "tournamentId": 12,
    "teamName": "Đội Phượng Hoàng Lửa",
    "amount": 300000.00,
    "referenceCode": "TN000012T000015A1B2C3D4E5",
    "paymentUrl": "https://sandbox.vnpayment.vn/paymentv2/vpcpay.html?vnp_Amount=30000000&vnp_Command=pay&vnp_TxnRef=TN000012...",
    "expiresAt": "2026-11-10T06:25:00Z"
  },
  "errors": null
}
```

---

### 6.4. Kiểm tra trạng thái thanh toán Lệ Phí Giải Đấu
- **Method & Endpoint:** `GET /api/payment/tournaments/{tournamentId:int}/teams/{teamId:int}/status`
- **Phân quyền:** `[Authorize]`
- **Route Parameters:** `tournamentId` (`int`), `teamId` (`int`).
- **Response (`200 OK` - `BaseResponse<TournamentFeePaymentResponse?>`):**
```json
{
  "success": true,
  "message": null,
  "data": {
    "transactionId": 72,
    "tournamentId": 12,
    "tournamentName": "Giải Cầu Lông Đôi Nam SportHub Cup 2026",
    "teamId": 15,
    "teamName": "Đội Phượng Hoàng Lửa",
    "teamStatus": "Confirmed",
    "amount": 300000.00,
    "paymentMethodCode": "VNPAY",
    "paymentStatus": "Confirmed",
    "referenceCode": "TN000012T000015A1B2C3D4E5",
    "paymentUrl": "https://sandbox.vnpayment.vn/...",
    "createdAt": "2026-11-10T06:10:00Z",
    "processedAt": "2026-11-10T06:11:30Z"
  },
  "errors": null
}
```

---

### 6.5. VNPay IPN Webhook (Xác nhận giao dịch tự động cho cả Booking & Giải đấu)
- **Method & Endpoint:** `GET /api/payment/vnpay/ipn`
- **Phân quyền:** `[AllowAnonymous]`
- **Query Parameters (Do VNPay gọi sang):** `vnp_TxnRef`, `vnp_Amount`, `vnp_ResponseCode`, `vnp_TransactionStatus`, `vnp_TransactionNo`, `vnp_SecureHash`, v.v.
- **Logic định tuyến tự động:**
  - Nếu `vnp_TxnRef` bắt đầu bằng `"TN"` ➔ Gọi `TournamentPaymentService.ProcessVnPayIpnAsync` ➔ Xác thực chữ ký HMAC-SHA512, cập nhật `PaymentTransactions.Status = Confirmed` và chuyển `TournamentTeam.Status = Confirmed`.
  - Nếu `vnp_TxnRef` bắt đầu bằng `"SH"` ➔ Gọi `PaymentService.ProcessVnPayIpnAsync` ➔ Xác thực chữ ký, cập nhật `PaymentTransactions.Status = Confirmed`, chuyển `Booking.BookingStatus = Confirmed`, cộng điểm tích lũy và phát sóng SignalR `SlotBooked`.
- **Response (`200 OK` - `VnPayIpnResponse`):**
```json
{
  "RspCode": "00",
  "Message": "Confirm Success"
}
```

---

### 6.6. VNPay Return URL (Điều hướng trình duyệt về Frontend)
- **Method & Endpoint:** `GET /api/payment/vnpay/return`
- **Phân quyền:** `[AllowAnonymous]`
- **Response (`302 Redirect`):**
  - Nếu là giao dịch Giải đấu (`TN...`): Redirect về `http://localhost:5173/player/my-tournaments?paymentResult=processing&tournamentId=12&teamId=15`.
  - Nếu là giao dịch Đặt sân (`SH...`): Redirect về `http://localhost:5173/player/my-bookings?paymentResult=processing&bookingId=90`.

---

## 7. Phân Hệ 6: Thống Kê Doanh Thu & Tỷ Lệ Lấp Đầy Sân (`[UC26]`)
- **Controller:** `backend/src/SportHub.API/Controllers/ReportController.cs`
- **Base Route:** `/api/reports`
- **Phân quyền:** `[Authorize(Roles = "ADMIN,STAFF")]`

---

### 7.1. Thống kê Doanh thu theo Cơ sở, Môn thể thao, Giờ vàng & Ngày (`[UC26]`)
- **Method & Endpoint:** `GET /api/reports/revenue`
- **Query Parameters (Nhận vào):**

| Tham số | Kiểu dữ liệu | Mặc định | Mô tả |
| :--- | :--- | :--- | :--- |
| `facilityId` | `int?` | `null` | ID cơ sở (`null` = Tất cả cơ sở) |
| `sportId` | `int?` | `null` | ID môn thể thao (`null` = Tất cả môn) |
| `from` | `DateOnly?` | `to - 6 ngày` | Ngày bắt đầu (`YYYY-MM-DD`) |
| `to` | `DateOnly?` | Hôm nay | Ngày kết thúc (`YYYY-MM-DD`) |
| `onlyPeakHours` | `bool` | `false` | `true`: Chỉ tính doanh thu từ các ca Giờ vàng (`17:00 - 21:00`) |

- **Response (`200 OK` - `BaseResponse<RevenueReportResponse>`):**
```json
{
  "success": true,
  "message": null,
  "data": {
    "facilityId": 0,
    "facilityName": "Tất cả cơ sở",
    "from": "2026-11-04",
    "to": "2026-11-10",
    "totalRevenue": 18500000.00,
    "totalBookings": 42,
    "dailyBreakdown": [
      {
        "date": "2026-11-09",
        "revenue": 3200000.00,
        "bookingCount": 8,
        "peakHourRevenue": 2100000.00,
        "offPeakRevenue": 1100000.00,
        "occupiedSlots": 16
      }
    ],
    "sportId": null,
    "sportName": "Tất cả môn thể thao",
    "bookingRevenue": 14000000.00,
    "tournamentRevenue": 3000000.00,
    "socialRevenue": 1500000.00,
    "peakHourRevenue": 10200000.00,
    "offPeakRevenue": 3800000.00,
    "totalBookedSlots": 85,
    "peakBookedSlots": 54,
    "facilityBreakdown": [
      {
        "facilityId": 1,
        "facilityName": "SportHub Quận 1",
        "bookingRevenue": 9000000.00,
        "tournamentRevenue": 2000000.00,
        "socialRevenue": 1000000.00,
        "totalRevenue": 12000000.00,
        "peakHourRevenue": 6800000.00,
        "offPeakRevenue": 2200000.00,
        "totalBookings": 28,
        "bookedSlotsCount": 56
      }
    ],
    "sportBreakdown": [
      {
        "sportId": 1,
        "sportName": "Cầu lông",
        "bookingRevenue": 8500000.00,
        "tournamentRevenue": 2000000.00,
        "socialRevenue": 900000.00,
        "totalRevenue": 11400000.00,
        "peakHourRevenue": 6200000.00,
        "offPeakRevenue": 2300000.00,
        "totalBookings": 25,
        "bookedSlotsCount": 50
      }
    ],
    "peakHourBreakdown": [
      {
        "timeSlotId": 13,
        "startTime": "17:00",
        "endTime": "18:00",
        "isPeakHour": true,
        "revenue": 2800000.00,
        "bookedCount": 14
      }
    ]
  },
  "errors": null
}
```

---

### 7.2. Thống kê Tỷ lệ lấp đầy sân theo Cơ sở, Môn, Giờ vàng & Từng sân (`[UC26]`)
- **Method & Endpoint:** `GET /api/reports/occupancy`
- **Query Parameters (Nhận vào):**

| Tham số | Kiểu dữ liệu | Mặc định | Mô tả |
| :--- | :--- | :--- | :--- |
| `facilityId` | `int?` | `null` | ID cơ sở (`null` = Tất cả cơ sở) |
| `sportId` | `int?` | `null` | ID môn thể thao (`null` = Tất cả môn) |
| `date` | `DateOnly?` | Hôm nay | Ngày báo cáo đơn lẻ (nếu không truyền `from`/`to`) |
| `from` | `DateOnly?` | `null` | Ngày bắt đầu khoảng thống kê |
| `to` | `DateOnly?` | `null` | Ngày kết thúc khoảng thống kê |
| `onlyPeakHours` | `bool` | `false` | `true`: Chỉ tính các khung giờ vàng (`IsPeakHour = true`) |

- **Response (`200 OK` - `BaseResponse<OccupancyReportResponse>`):**
```json
{
  "success": true,
  "message": null,
  "data": {
    "facilityId": 0,
    "date": "2026-11-10",
    "totalSlots": 560,
    "occupiedSlots": 210,
    "occupancyRate": 37.5,
    "courtBreakdown": [
      {
        "courtId": 1,
        "courtName": "Sân Cầu Lông 01",
        "totalSlots": 112,
        "occupiedSlots": 64,
        "facilityId": 1,
        "facilityName": "SportHub Quận 1",
        "sportId": 1,
        "sportName": "Cầu lông",
        "occupancyRate": 57.1,
        "peakTotalSlots": 28,
        "peakOccupiedSlots": 24,
        "peakOccupancyRate": 85.7
      }
    ],
    "facilityName": "Tất cả cơ sở",
    "from": "2026-11-04",
    "to": "2026-11-10",
    "sportId": null,
    "sportName": "Tất cả môn thể thao",
    "peakTotalSlots": 140,
    "peakOccupiedSlots": 112,
    "peakOccupancyRate": 80.0,
    "offPeakTotalSlots": 420,
    "offPeakOccupiedSlots": 98,
    "offPeakOccupancyRate": 23.3,
    "facilityBreakdown": [
      {
        "facilityId": 1,
        "facilityName": "SportHub Quận 1",
        "activeCourtsCount": 3,
        "totalSlots": 336,
        "occupiedSlots": 150,
        "occupancyRate": 44.6,
        "peakTotalSlots": 84,
        "peakOccupiedSlots": 72,
        "peakOccupancyRate": 85.7
      }
    ],
    "sportBreakdown": [
      {
        "sportId": 1,
        "sportName": "Cầu lông",
        "activeCourtsCount": 3,
        "totalSlots": 336,
        "occupiedSlots": 150,
        "occupancyRate": 44.6,
        "peakTotalSlots": 84,
        "peakOccupiedSlots": 72,
        "peakOccupancyRate": 85.7
      }
    ],
    "hourlyBreakdown": [
      {
        "timeSlotId": 13,
        "startTime": "17:00",
        "endTime": "18:00",
        "isPeakHour": true,
        "totalSlots": 35,
        "occupiedSlots": 30,
        "occupancyRate": 85.7
      }
    ]
  },
  "errors": null
}
```

---

### 7.3. Truy vấn tổng hợp Dashboard Analytics (Dành cho biểu đồ Recharts trên Admin Dashboard) (`[UC26]`)
- **Method & Endpoint:** `GET /api/reports/analytics`
- **Query Parameters (Nhận vào):** `facilityId?`, `sportId?`, `from?`, `to?`, `onlyPeakHours=false` (Tương tự mục 7.1).
- **Response (`200 OK` - `BaseResponse<DashboardAnalyticsResponse>`):**
```json
{
  "success": true,
  "message": null,
  "data": {
    "revenue": { /* Đối tượng RevenueReportResponse như mục 7.1 */ },
    "occupancy": { /* Đối tượng OccupancyReportResponse như mục 7.2 */ }
  },
  "errors": null
}
```

---

## 8. Kịch Bản Kiểm Thử End-to-End Toàn Luồng (`[UC10 -> UC28]`)

1. **Bước 1 — Khởi tạo & Mở đăng ký Giải đấu (`[UC18]`):**
   - Admin gọi `POST /api/tournaments` với `maxTeams = 4` (hoặc `8`), `entryFee = 300000`, `status = "OpenReg"`.
2. **Bước 2 — Đăng ký Đội & Thanh toán Lệ phí Giải (`[UC19, UC28]`):**
   - Người chơi gọi `POST /api/tournaments/{id}/teams` kèm SĐT đồng đội (`memberPhones`).
   - Người chơi gọi `POST /api/payment/tournaments/{tournamentId}/teams/{teamId}/vnpay` để lấy URL thanh toán VNPay Sandbox.
   - Sau khi thanh toán trên VNPay Sandbox, Webhook `GET /api/payment/vnpay/ipn` tự động xác nhận `PaymentTransactions.Status = Confirmed` và chuyển `TournamentTeam.Status = Confirmed`.
3. **Bước 3 — Sinh Nhánh đấu Nhị phân (`[UC20]`):**
   - Admin/Staff gọi `POST /api/tournaments/{tournamentId}/bracket` để tự động xếp hạt giống theo `SkillRating`, sinh cây nhị phân các vòng và xử lý `BYE`.
4. **Bước 4 — Trọng tài Nhập tỉ số Real-time & Đẩy đội thắng (`[UC20, UC21]`):**
   - Các trình duyệt mở trang Nhánh đấu tự động kết nối SignalR `/hubs/tournament` và gọi `JoinTournamentGroup(tournamentId)`.
   - Trọng tài gọi `PUT /api/tournaments/{tournamentId}/bracket/matches/{matchId}/sets/{setNumber}` nhập điểm từng set (`21-15`, `21-18`).
   - Khi một đội thắng đủ 2 set, hệ thống tự động đưa đội đó vào trận vòng tiếp theo (`NextMatchId`) và phát sự kiện `BracketUpdated` cập nhật giao diện trực tiếp không cần tải lại trang.
5. **Bước 5 — Bán sân tại quầy POS, Check-in & Check-out (`[UC10, UC11]`):**
   - Lễ tân nhập SĐT trên màn hình POS ➔ Gọi `GET /api/pos/customers?keyword=090...` chọn thành viên ➔ Gọi `POST /api/pos/bookings` để tạo đơn xác nhận ngay & cộng điểm thưởng.
   - Khi khách đến nhận sân, Lễ tân bấm vào đơn tại màn hình Check-in ➔ Mở cửa sổ Quản lý đơn (`GET /api/checkin/bookings/{bookingId}`) ➔ Bấm Check-in (`POST /api/checkin/bookings/{bookingId}/check-in-all`) và khi hết giờ bấm Check-out trả sân (`POST /api/checkin/bookings/{bookingId}/checkout`).
6. **Bước 6 — Xem Biểu đồ Doanh thu & Tỷ lệ lấp đầy sân trên Admin Dashboard (`[UC26]`):**
   - Admin mở trang `/admin/reports` (sử dụng thư viện `recharts`), hệ thống gọi `GET /api/reports/analytics` hiển thị trực quan biểu đồ Doanh thu đa nguồn (Đặt sân, Giải đấu, Social) và Tỷ lệ lấp đầy sân theo Cơ sở, Môn thể thao và Khung giờ vàng (`17:00 - 21:00`).
