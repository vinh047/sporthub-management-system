# Những chỗ đã sửa – SportHub (đợt rà soát 07/12/2026)

Tài liệu này ghi lại toàn bộ thay đổi của đợt rà soát mã nguồn SportHub: kiểm tra đủ chức năng theo **Bảng liệt kê chức năng** và **đặc tả dự án ban đầu**, sửa lỗi, kiểm tra dữ liệu, phân quyền – bảo mật, responsive và clean code.

## 0. Kết quả kiểm tra

| Hạng mục | Lệnh | Kết quả |
|---|---|---|
| Biên dịch backend | `dotnet build backend/SportHub.slnx` | Thành công, 0 lỗi |
| Test backend | `dotnet test backend/SportHub.slnx` | **161 test: 160 đạt, 0 lỗi, 1 bỏ qua** (test hai người giữ cùng slot cần SQL Server thật) |
| Kiểm kiểu frontend | `npx tsc -b` | 0 lỗi |
| Lint frontend | `npm run lint` | 0 lỗi (còn cảnh báo React Compiler có từ trước) |
| Build frontend | `npm run build` | Thành công |

Chưa chạy thử giao diện trên trình duyệt thật với backend + SQL Server (máy rà soát không có SQL Server). Trước khi nộp nên chạy thử các luồng ở mục 8.

**Việc cần làm trước khi chạy:**

```bash
cd backend
dotnet ef database update --project src/SportHub.Infrastructure --startup-project src/SportHub.API   # áp migration mới
cd src/SportHub.API
dotnet user-secrets set "Jwt:Secret" "<chuoi-ngau-nhien-toi-thieu-32-ky-tu>"                          # chỉ cần cho môi trường không phải Development
```

---

## 1. Đối chiếu chức năng (28 use case)

| UC | Chức năng | Trước rà soát | Sau rà soát |
|---|---|---|---|
| UC01 | Đăng ký | Có; SĐT chỉ kiểm 9–15 số, mật khẩu ≥ 6, trùng SĐT trả 409 | SĐT di động VN, mật khẩu ≥ 8 có hoa/thường/số, trùng SĐT trả 400 đúng đặc tả |
| UC02 | Đăng nhập JWT | Có; token còn hạn vẫn dùng được khi tài khoản bị khoá | Khoá giữa phiên → 401; giới hạn 10 lần/phút/IP |
| UC03 | Phân quyền nhân viên | Có; tài khoản không phải Staff trả 500, nhật ký thiếu quyền cũ/mới | Trả 400; nhật ký có dữ liệu trước/sau; bắt buộc gán chi nhánh |
| UC04 | Cơ sở, sân con | Có; thiếu kiểm dữ liệu; Staff tạo được sân | Kiểm đủ; chỉ Admin tạo/ngừng sân; bật/tắt cơ sở |
| UC05 | Bảng giá động | Có; giờ cao điểm 17–21h | **17–22h** đúng đặc tả; giới hạn giá |
| UC06 | Khoá sân bảo trì | **Thiếu** cảnh báo khách bị ảnh hưởng, thiếu SignalR | Xem trước danh sách khách, bắt buộc xác nhận, bắn SignalR, mở khoá |
| UC07 | Lịch sân real-time | Có | Thêm trạng thái Đang sử dụng, Ngoài giờ, Giải đấu |
| UC08 | Giữ slot, chống trùng | Khách chưa đăng nhập vẫn giữ được chỗ; chưa có chiết khấu hạng | Bắt buộc đăng nhập Player; chiết khấu hạng; 409 khi trùng |
| UC09 | Job nhả slot | Có thể ghi đè đơn vừa thanh toán thành “Đã huỷ” | Mỗi đơn một transaction, đọc lại trạng thái; trả voucher về ví |
| UC10 | POS đặt nhanh | Không có transaction (trùng slot), mã đơn có thể trùng | Khoá slot, kiểm phương thức, chặn Staff khác cơ sở (403) |
| UC11 | Check-in | Có; thiếu kênh mã đơn | Thêm kênh mã đơn; đơn cơ sở khác → 403 |
| UC12 | No-Show | **Chưa làm** (job chỉ có TODO) | Quét mỗi phút, −20 uy tín, < 40 khoá tài khoản |
| UC13 | Huỷ sân, hoàn tiền | Có 100/50/0% | Chặn huỷ đơn đã check-in; trả voucher |
| UC14 | Tạo buổi Social | Có; cho số slot = 1 | Slot ≥ 2; chặn trùng lịch; bắn SignalR khoá sân |
| UC15 | Mua vé Social | Vé có phí kẹt ở “Chờ thanh toán” (không có cách xác nhận) | Thêm xác nhận chuyển khoản, mã vé điện tử SOC-000123 |
| UC16 | Điểm danh Social | Chỉ check-in theo id vé | Check-in bằng mã vé hoặc SĐT, +2 uy tín |
| UC17 | Huỷ vé Social | Huỷ < 6 giờ bị từ chối (sai đặc tả) | Cho huỷ: mất tiền, −10 uy tín; huỷ sớm hoàn 100% bằng voucher |
| UC18 | Tạo giải | Có; ngày tháng, trạng thái không kiểm | Kiểm hạn đăng ký < khai mạc ≤ kết thúc; chỉ chuyển trạng thái hợp lệ |
| UC19 | Đăng ký đội, lệ phí VNPay Sandbox | Tự tạo tài khoản cho SĐT lạ với mật khẩu cố định (lỗ hổng) | VĐV phải có tài khoản, uy tín ≥ 60; chống ghi nhận tiền trùng; chỉ đội trưởng trả |
| UC20 | Sinh nhánh đấu | Thiếu bốc thăm ngẫu nhiên / theo AI, thiếu xếp sân – giờ; **thể thức vòng tròn chưa sinh được** | Đủ 3 cách xếp hạt giống; tự xếp sân, giờ; **thêm sinh lịch vòng tròn + bảng xếp hạng** |
| UC21 | Nhập tỉ số real-time | Có; hoàn tất trận không kích hoạt AI Rating | Tự chạy AI Rating và +2 uy tín sau trận |
| UC22 | Khuyến mãi | Chỉ tạo mới | Danh sách, sửa, bật/tắt, số lượt đã dùng |
| UC23 | Ưu đãi khi thanh toán | Không có chiết khấu hạng; tích điểm tính ở 3 chỗ với ngưỡng hạng sai | Bạc 3% / Vàng 5% / Kim Cương 10%; nhập thẳng mã; 10.000đ = 1 điểm, hạng 500/1.500/3.000 |
| UC24 | CRM tự động | Job sinh nhật chạy 00:05 và chỉ xét đúng ngày | 00:00, xét cả tuần, không tặng trùng; Win-back 30 ngày |
| UC25 | AI Skill Rating | Ngưỡng nhãn sai (Beginner < 2.00), chưa tính biên độ tỉ số | Ngưỡng đúng (< 2.50 / 3.50 / 4.50), có margin of victory, gắn cờ trận bất thường |
| UC26 | Báo cáo | Staff xem được mọi cơ sở; thiếu phân rã nguồn, phương thức | Staff chỉ xem cơ sở mình; thêm phân rã nguồn và phương thức; giờ cao điểm 17–22h |
| UC27 | Lịch sử uy tín, trình độ | Có | Giữ nguyên |
| UC28 | VietQR + xác nhận chuyển khoản | **Chưa có** | Có mã VietQR động, nút xác nhận; hết hạn → 400 “Khung giờ giữ chỗ đã hết hạn.” |

Kết luận: sau rà soát, **mọi chức năng trong Bảng liệt kê chức năng đều đã có** ở cả backend và giao diện.

---

## 2. Bảo mật và phân quyền

| Vấn đề | Đã sửa |
|---|---|
| Khoá `Jwt:Secret`, `PasswordReset:OtpSecret` thật bị commit trong `appsettings.json` | Để trống, đọc từ biến môi trường / user-secrets; thiếu khoá thì API dừng khi khởi động. **Nên đổi khoá cũ vì đã lộ trong lịch sử git.** |
| Ai cũng tạo được tài khoản ADMIN/STAFF demo mật khẩu cố định trên mọi môi trường | Chỉ bật khi `Auth:EnableDemoAccounts=true` (Development) |
| Đăng ký đội giải tự tạo tài khoản cho SĐT lạ với mật khẩu `Test@1234` | Bỏ; thành viên phải là tài khoản người chơi có sẵn |
| `POST /api/booking/hold` không cần đăng nhập | Bắt buộc vai trò PLAYER |
| Token còn hạn vẫn dùng được sau khi tài khoản bị khoá / đổi vai trò / đổi cơ sở | Kiểm lại mỗi 15 giây, trả 401 |
| Không giới hạn số lần đăng nhập / OTP | 10 yêu cầu/phút/IP, vượt thì 429 |
| Staff có quyền REPORT xem báo cáo mọi cơ sở | Chỉ cơ sở được phân công (kiểm ở server) |
| Staff có quyền PLAYER khoá / mở người chơi | Chỉ Admin |
| Staff tạo / ngừng sân | Chỉ Admin |
| POS nhận đơn của cơ sở khác | 403 |
| IPN VNPay in cả query có chữ ký ra console | Chỉ ghi mã tham chiếu và mã phản hồi |
| Trùng khoá duy nhất (hai người đăng ký cùng SĐT cùng lúc) trả 500 | Trả 400 / 409 |
| Frontend lưu danh sách quyền trong localStorage; token hết hạn vẫn coi là đăng nhập | Chỉ lưu token + thông tin hiển thị; hết hạn thì đăng xuất sạch |
| Gói `AutoMapper 16.2.0` có lỗ hổng mức cao (GHSA-6vhm-j9h7-f9gh, GHSA-gpwp-5797-mjff) dù mã không dùng | Gỡ khỏi `SportHub.Application.csproj`; `dotnet list package --vulnerable` không còn gói lỗi |
| 4 lỗ hổng mức cao ở gói frontend: `react-router` < 7.18.5 (DoS, prototype pollution), `follow-redirects` 1.16.0–1.16.1 (qua axios), `ws` < 7.5.14 (qua SignalR) | Nâng `react-router-dom` ^7.18.7, `axios` ^1.22.0 và cập nhật `pnpm-lock.yaml`; `pnpm audit --prod` báo không còn lỗ hổng |

---

## 3. Kiểm tra dữ liệu hợp lệ

- **Backend:** gom quy tắc vào `Application/Common/InputRules.cs`, `PhoneNumberRules.cs`: SĐT di động VN, hotline (di động, máy bàn 02x, 1800/1900), mật khẩu 8–100 ký tự có hoa/thường/số, họ tên, ngày sinh, độ dài tên – địa chỉ cơ sở, giờ đóng > giờ mở, giá > 0, % 0–100, ngày giải đấu, số slot ≥ 2, trình độ 1–5 và min ≤ max, lý do huỷ / bảo trì. Lỗi trả 400 kèm thông báo tiếng Việt.
- **Frontend:** bộ hàm chung `src/utils/validation.ts` khớp quy tắc backend; mọi form hiện lỗi ngay dưới ô, chặn bấm gửi 2 lần, cắt khoảng trắng, không cho chọn ngày quá khứ khi đặt sân / tạo giải / khoá bảo trì.

---

## 4. Giao diện, responsive, font

- Nạp font Inter có bộ ký tự tiếng Việt (`subset=vietnamese`), fallback font hệ thống.
- Chặn tràn ngang toàn trang; chiều cao `100dvh` có fallback `100vh`; ô ngày / giờ hiển thị đúng trên Safari iOS.
- Menu quản trị thành menu trượt trên điện thoại / máy tính bảng; sidebar cố định từ 1024px. Menu người chơi không chen chúc ở 1024–1279px.
- Bảng rộng cuộn ngang; lưới lịch sân giữ cột tên sân khi cuộn; sơ đồ nhánh đấu cuộn hai chiều.
- Dialog không tràn màn hình, nút đóng 40×40px, vùng bấm ≥ 40px.
- Các trang tải dữ liệu đủ trạng thái đang tải / rỗng / lỗi / không quyền; thông báo lỗi HTTP 400/401/403/404/409/429/5xx thống nhất bằng tiếng Việt.
- Thêm trang **Lịch sân hôm nay** cho nhân viên (menu cũ trỏ tới trang không tồn tại).
- Sửa chữ sai chính tả, chữ lẫn tiếng Anh.
- Sửa lỗi **làm mất ngày sinh** khi người chơi cập nhật trình độ.

---

## 5. Nối giao diện với chức năng mới

| Màn hình | Đã thêm |
|---|---|
| Đặt sân (người chơi) | Ô nhập mã giảm giá; thanh toán bằng VietQR (ảnh QR, số tài khoản, nội dung chuyển khoản) và nút “Xác nhận đã chuyển khoản”; VNPay giữ làm lựa chọn thứ hai; hiển thị giá niêm yết và chiết khấu hạng |
| Vé Social của tôi | Mã vé điện tử, nút xác nhận chuyển khoản, cảnh báo huỷ sát giờ (mất tiền, −10 uy tín), mã voucher hoàn tiền |
| Chuông thông báo | Nút “Đọc tất cả” |
| Lịch sân | Màu trạng thái Đang sử dụng, Ngoài giờ mở cửa, Giải đấu |
| Đăng ký / đổi mật khẩu / quên mật khẩu | Luật mật khẩu và SĐT mới |
| Khoá sân bảo trì | Xem trước danh sách khách bị ảnh hưởng (mã đơn, tên, SĐT, giờ, số tiền) rồi mới xác nhận khoá; lịch bảo trì sắp tới; nút mở khoá |
| Khuyến mãi | Danh sách mọi mã (đang chạy / chưa bắt đầu / hết hạn / hết lượt / đã tắt), “Đã dùng X/Y lượt”, sửa mã, bật/tắt |
| Cơ sở, sân & bộ môn | Admin xem cả cơ sở đã ngừng, bật/tắt cơ sở; tạo / ngừng sân chỉ hiện với Admin |
| Social (quản trị) | Check-in nhanh bằng mã vé hoặc SĐT; bảng hiện mã vé, SĐT; lỗi form tạo buổi hiện dưới từng ô |
| Giải đấu (quản trị) | Chọn cách xếp hạt giống (thứ tự đăng ký / bốc thăm ngẫu nhiên / theo trình độ AI); mỗi trận hiện sân + giờ; Admin chấp nhận trận AI gắn cờ (chỉ hiện ở trận bị gắn cờ); **giải vòng tròn hiển thị lịch theo lượt + bảng xếp hạng** |
| Báo cáo | Biểu đồ + bảng doanh thu theo nguồn (online, POS, Social, giải đấu) và theo phương thức thanh toán |
| Nhân viên / người chơi | Bắt buộc chọn cơ sở khi tạo nhân viên; nút khoá / mở người chơi chỉ hiện với Admin |
| POS, lễ tân, lịch sân nhân viên | Chú thích màu trạng thái; POS chỉ chọn được ô trống, ô bị chặn ghi lý do; check-in theo mã đơn; huỷ tại quầy chọn hoàn 0/50/100% |

---

### Bổ sung ở backend trong bước nối giao diện

- `RoundRobinGenerator.cs` (mới): sinh lịch vòng tròn bằng thuật toán xoay vòng, bảng xếp hạng (thắng → hiệu số set → hiệu số điểm). `TournamentBracketService` cho phép sinh lịch, nhập tỉ số và kết thúc giải vòng tròn; `TournamentBracketDto` thêm `standings`.
- `BracketMatchDto` thêm `ratingFlagged`; `ITournamentRepository.GetRatingFlaggedMatchIdsAsync` tìm các trận AI Rating đang gắn cờ chờ duyệt.
- `ReportService`: giờ cao điểm mặc định 17–22h (trước 17–21h, lệch với bảng giá).

## 6. Cơ sở dữ liệu

- **Migration mới:** `20261207100000_AddBookingVoucherAndPeakHours`: thêm `Bookings.UserVoucherId` (khoá ngoại tới `UserVouchers`, mỗi voucher gắn tối đa một đơn); cập nhật giờ cao điểm mặc định 17:00–22:00. Snapshot đã cập nhật khớp. Không sửa migration cũ.
- Tổng số bảng: **40** (yêu cầu tối thiểu 25).
- Dữ liệu mẫu: nhãn trình độ và hạng thành viên của người chơi mẫu tính lại theo đúng ngưỡng (trình độ 2.50/3.50/4.50; hạng 500/1.500/3.000 điểm).

---

## 7. Clean code

- Gỡ `MatchRoom` (mọi API ném `NotImplementedException`, đặc tả đã đổi sang Social) và enum `RoomStatus`, `MemberStatus` không dùng.
- Gỡ `PUT /api/auth/sport-profile` (không làm gì nhưng báo thành công).
- Bỏ đăng ký DI trùng trong `Program.cs`.
- Gom quy tắc bị chép lặp: tích điểm / hạng (`LoyaltyPolicy`), uy tín (`ReputationRules`), hoàn tiền (`CancellationRefundPolicy`), mã đơn (`BookingCodes`), giờ Việt Nam (`VietnamTime`, thay `DateTime.Now` giờ máy chủ), trạng thái slot (`SlotStatuses`).
- Định dạng lại 20+ tệp JSX bị vỡ định dạng (`App.tsx`, `AdminLayout.tsx`, …).
- Cài đặt `ReputationService` (trước là `NotImplementedException`).

---

## 8. Test đã thêm / sửa

| Tệp | Nội dung |
|---|---|
| `BookingPaymentRulesTests.cs` (mới, 29 ca) | Chiết khấu hạng, mốc hoàn tiền, voucher (cộng dồn, trả khi huỷ, giờ thấp điểm), VietQR hết hạn / thành công / chặn người khác, No-Show −20 và khoá, cảnh báo bảo trì, POS chặn Staff khác cơ sở |
| `AccountSocialTournamentRulesTests.cs` (mới) | SĐT, mật khẩu, margin of victory, trận bất thường, sinh nhật trong tuần (cả giao thừa, 29/02), mã vé, huỷ vé sớm / muộn, đăng ký trùng SĐT, tài khoản demo, ngày giải đấu, IPN muộn |
| `TournamentBracketTests.cs` | Thêm ca vòng tròn (mỗi cặp gặp một lần, kết thúc + xếp hạng) và ca cờ AI Rating (chỉ trận còn bị gắn cờ mới có `ratingFlagged`). **Test:** ca cũ “RoundRobin bị từ chối sinh nhánh” đổi thành thể thức không tồn tại `Swiss`, vì nay vòng tròn đã được hỗ trợ |
| `SkillRatingPolicyTests.cs`, `SocialWeek8BoundaryTests.cs` | **Test:** sửa kỳ vọng ngưỡng nhãn trình độ từ 2.00 sang 2.50 cho đúng đặc tả mục 3.5 |
| `TournamentAndPosCheckInTests.cs` | Lấy ngày theo giờ Việt Nam thay vì giờ máy chủ (không nới kiểm tra) |

**Nên chạy thử trên máy có SQL Server:** đăng ký → đặt sân → áp mã → VietQR → xác nhận → check-in tại quầy; mua vé Social → xác nhận → điểm danh; tạo giải → đăng ký đội → VNPay Sandbox → sinh nhánh → nhập tỉ số; khoá sân bảo trì có khách bị ảnh hưởng.

---

## 9. Còn lại / lưu ý

- Nút “Xác nhận đã chuyển khoản” là **giả lập** theo UC28: người chơi tự xác nhận. Khi chạy thật cần thay bằng webhook ngân hàng có chữ ký.
- Đơn trả bằng VietQR / tiền mặt khi huỷ cần nhân viên hoàn tiền tay; chỉ VNPay tự gửi yêu cầu hoàn.
- Huỷ đơn đã thanh toán không thu hồi điểm Loyalty; hoàn tác check-in không trừ lại +2 uy tín (đặc tả không nói rõ).
- Đội đăng ký chưa đóng lệ phí vẫn tính vào số đội tối đa cho tới khi bị loại.
- Chưa có API cho Admin huỷ giao dịch VNPay đang chờ dưới 24 giờ (phải chờ hết 24 giờ).
- Ngưỡng “trận bất thường” của AI Rating là heuristic chung, chưa phân biệt luật từng môn.
- Lịch sân vẫn truy vấn từng ô, có thể chậm khi một cơ sở có rất nhiều sân.
- Còn cảnh báo lint React Compiler (`set-state-in-effect`) có từ trước; không ảnh hưởng chạy.
