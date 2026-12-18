# ICTU Campus Maintenance Requests

Hệ thống **Báo hỏng & Theo dõi Sửa chữa Cơ sở vật chất Giảng đường ICTU** (Team 5 — biến đổi từ nền tảng Clean Architecture của `DormFix` theo [PRD_Campus_Maintenance_Request.md](../PRD_Campus_Maintenance_Request.md)).

## Phạm vi & Điểm nổi bật (PRD v2.0 / CR-02)
- **3 vai trò nghiệp vụ chính (+ SuperAdmin):** `Student`, `Coordinator`, `Technician` (thuộc `MaintenanceTeam`), `SuperAdmin`.
- **Vòng đời 7 trạng thái OOP chặt chẽ:** `Received` → `NeedsInformation` ↔ `Received` → `Assigned` → `InProgress` → `Resolved` → `Closed` (và `Cancelled` kèm liên kết phiếu trùng).
- **CR-02 (Bỏ nghiệm thu sinh viên):** Sinh viên chỉ báo hỏng và theo dõi tiến độ; Kỹ thuật viên cập nhật kết quả + ảnh sau sửa, Điều phối viên xác minh và đóng phiếu (kèm cảnh báo phiếu `Resolved` chờ đóng quá 3 ngày làm việc & cảnh báo lỗi tái diễn 7 ngày).
- **Loại trừ tuyệt đối ngoài phạm vi:** Không có ứng phó khẩn cấp (chỉ có rào chắn cảnh báo mềm `EmergencyGuardrail` điều hướng gọi hotline an toàn, loại trừ ngữ cảnh *"cháy bóng đèn"*), không có thanh toán/nhà thầu, không có các phân hệ KTX thừa (SOS, gửi xe, điện nước, SePay, cư trú nội trú, bảng tin KTX).
- **Giao diện Web/PWA song ngữ Việt / Anh (`VI / EN`)** phân module gọn trong `src/CampusMaintenance.Api/wwwroot/`.

## Chạy nhanh trên máy local (SQLite Development — 1 lệnh)

```powershell
dotnet run --project src/CampusMaintenance.Api/CampusMaintenance.Api.csproj
```

Sau đó mở trình duyệt tại `http://localhost:5080` (hoặc quét thử link QR phòng học: `http://localhost:5080/?qrToken=QR-C2-201`).

### Danh mục 5 tòa giảng đường ICTU được seed sẵn
- **C2 — Giảng đường C2:** 3 tầng (`C2-101`..`C2-302`)
- **C3 — Giảng đường C3:** 5 tầng (`C3-101`..`C3-502`)
- **C4 — Giảng đường C4:** 4 tầng (`C4-101`..`C4-402`)
- **C5 — Giảng đường C5:** 5 tầng (`C5-101`..`C5-502`)
- **C6 — Giảng đường C6:** 7 tầng (`C6-101`..`C6-702`)

### Tài khoản demo sẵn có trong môi trường Development (mật khẩu chung: `Campus@2026!`)
| Tài khoản | Vai trò | Mô tả |
|---|---|---|
| `SV2026001` | Student | Nguyễn Văn Minh (Sinh viên A) |
| `SV2026002` | Student | Trần Thị Hoa (Sinh viên B — test phân quyền R05) |
| `COORD01` | Coordinator | Lê Thị Lan (Điều phối viên CSVC) |
| `TECH-ELEC-01` | Technician | Phạm Văn Hùng (Tổ Điện – Quạt – Chiếu sáng) |
| `TECH-AV-01` | Technician | Vũ Minh Tuấn (Tổ Thiết bị Giảng đường AV) |
| `ADMIN01` | SuperAdmin | Quản trị danh mục & tài khoản ICTU |

## Chạy kiểm thử tự động (`T01–T08`)

```powershell
dotnet test CampusMaintenance.sln
```
