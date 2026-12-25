# Plan sửa lỗi và cập nhật logic

Đường dẫn tính từ thư mục `HorusVis/`. Backend service nằm ở `backend/src/HorusVis.Business/Services/`.

## Đợt 1: Lỗi làm sai chức năng hoặc sai số liệu (đã làm xong, 2026-12-24)

### 1. Tạo issue bị trùng mã
- **Vấn đề:** `IssuesService.GetNextIssueCodeAsync` tính mã tiếp theo theo từng project, nhưng `IX_Issues_IssueCode` bắt duy nhất toàn hệ thống. Chỉ project đang giữ mã lớn nhất (WEBAPP) tạo được issue, các project khác sẽ trùng mã.
- **Sửa:** lấy mã lớn nhất trên toàn bảng (so sánh theo số, không theo chuỗi), hoặc dùng sequence của PostgreSQL để tránh trùng khi tạo đồng thời.
- **Xong khi:** tạo liên tiếp issue ở cả 5 project đều thành công.

### 2. Danh sách project không hiện description
- **Vấn đề:** `ProjectsService` (truy vấn danh sách) và `ProjectListItem` không có `Description`, nên mọi card hiện "No project description available".
- **Sửa:** thêm `Description` vào model, vào phần `Select` và phần map. Kiểm tra mapping trong `projectsService.ts`.
- **Xong khi:** card hiển thị đúng mô tả trong DB, form Edit không làm mất mô tả cũ.

### 3. Bug Density bỏ qua khoảng thời gian
- **Vấn đề:** `ReportsService.GetBugDensityAsync` nhận `days` nhưng không lọc.
- **Sửa:** tính issue chưa đóng cộng với issue đóng trong `days` ngày gần nhất.
- **Xong khi:** đổi `days` làm số resolved thay đổi đúng.

### 4. Velocity và Team Performance dùng sai ngày hoàn thành
- **Vấn đề:** dùng `UpdatedAt`, nên sửa lại task đã Done từ lâu sẽ làm task được tính lại.
- **Sửa:** thêm cột `CompletedAt` cho `Tasks` (migration). Set khi chuyển sang Done, xoá khi rời Done. Backfill từ `UpdatedAt` cho task đang Done. Report dùng `CompletedAt`.
- **Xong khi:** sửa tiêu đề một task Done cũ không làm Velocity thay đổi.

### 5. CSV lỗi font tiếng Việt
- **Sửa:** thêm UTF-8 BOM trong `ReportExportService`. Đặt tên file theo `yyyy-MM-dd` trong `ReportsController` (hiện tên có dấu `/`).
- **Xong khi:** mở bằng Excel hiển thị đúng tên tiếng Việt.

## Đợt 2: Đã chốt theo cột Đề xuất và làm xong (2026-12-24)

| Câu hỏi | Hiện tại | Đề xuất |
|---|---|---|
| Issue `Resolved` / `Verified` có còn là "active bug" không? | Có, chỉ loại `Closed` | Giữ cho KPI, nhưng loại khỏi Top Critical Issues |
| "Critical Priority" đếm theo Priority hay Severity? | Priority | Giữ Priority, đổi nhãn cho rõ |
| Ai được xem report của project? | Mọi user đã đăng nhập | Chỉ member của project và admin |

Phân quyền cần kiểm tra ở cả 6 endpoint trong `ReportsController`.

## Đợt 3: Hoàn thiện tính năng (đã làm xong, 2026-12-24)

1. Thêm bộ lọc project trên `Reports.tsx` (API đã nhận `projectId`).
2. Cho chọn khoảng thời gian 7 / 30 / 90 ngày bằng nút lịch, áp dụng cho các endpoint và export.
3. Tính trend của 4 KPI so với kỳ trước (các field `*Trend` đang trả `null`) và hiển thị trên `StatCard`.

## Kiểm thử

Thêm test trong `backend/tests/` cho: sinh mã issue, công thức 4 KPI, lọc theo `days`, `CompletedAt` và phân quyền report.
