# Danh mục Vai trò (Roles) sau Tái cấu trúc Phase 4 (Chuẩn TT 26/2013/TT-BYT)

Tài liệu tổng hợp ánh xạ từ **3 vai trò cũ** (`CLIN`, `DON`, `BBNK` — đã chuyển sang `IsActive = false`) sang **8 vai trò chuyên biệt chuẩn chức danh** cùng 2 vai trò quản trị giữ nguyên (`SYS`, `MGT`), kèm danh sách quyền (`Permissions`) và tài khoản kiểm thử tương ứng.

---

## 1. Bảng ánh xạ Vai trò cũ -> Vai trò mới

| Vai trò cũ *(Đã ngưng kích hoạt)* | Vai trò mới *(Active)* | Tên hiển thị | Mô tả ngắn chức năng | Tài khoản seed *(Mật khẩu mặc định: `password123`, riêng `admin`: `admin123`)* |
| :--- | :--- | :--- | :--- | :--- |
| `CLIN` | **`CLIN_DOCTOR`** | Bác sĩ Lâm sàng | Lập, sửa nháp, gửi, hủy y lệnh yêu cầu máu và theo dõi tiến độ cấp phát của khoa. | `doctor`, `doctor_clin` |
| `CLIN` | **`CLIN_NURSE`** | Điều dưỡng Lâm sàng | Quét nhận bàn giao lô túi máu, đối chiếu truyền máu tại giường và lập phiếu hoàn trả máu. | `nurse_clin` |
| `DON` | **`SCREENING_DOCTOR`** | Bác sĩ Khám sàng lọc | Xem tờ khai tiền sử, khám lâm sàng và kết luận đạt / tạm hoãn / không đạt hiến máu. | `doctor_screening` |
| `DON` | **`PHLEBOTOMIST`** | KTV Tiếp nhận & Lấy máu | Tiếp nhận tình nguyện viên, check-in lịch hẹn, nhập sinh hiệu/test nhanh và thực hiện phiên lấy máu. | `donorstaff`, `phlebotomist` |
| `BBNK` | **`INVENTORY_TECH`** | KTV Kho & Điều phối máu | Tiếp nhận túi máu, quản lý tủ lưu trữ, điều phối giữ chỗ/xuất lô, kiểm định hoàn trả và đề xuất tiêu hủy. | `bloodbank`, `inventory_tech`, `disposal_tester` |
| `BBNK` | **`LAB_TECH`** | KTV Xét nghiệm | Thực hiện và ghi nhận kết quả xét nghiệm sàng lọc vi sinh (TTI) và định nhóm máu. | `lab_tech` |
| `BBNK` | **`PROCESSING_TECH`** | KTV Điều chế chế phẩm | Phân tách túi máu toàn phần đạt chuẩn thành các chế phẩm máu con (`PRBC`, `FFP`, `PLT`). | `processing_tech` |
| `BBNK` | **`BB_HEAD`** | Trưởng khoa / KTV trưởng NHM | Phê duyệt kết quả xét nghiệm, duyệt giải phóng kho, duyệt tiêu hủy, cấu hình chế phẩm y khoa và tra cứu audit. | `bb_head` |
| `MGT` *(Giữ nguyên)* | **`MGT`** | Ban Giám đốc / Quản lý | Giám sát toàn viện (chỉ đọc), phê duyệt/từ chối chiến dịch hiến máu, duyệt tiêu hủy và tra cứu nhật ký kiểm toán. | `manager` |
| `SYS` *(Giữ nguyên)* | **`SYS`** | Quản trị hệ thống | Quản trị tài khoản người dùng, phân quyền vai trò, cấu hình danh mục chế phẩm y khoa và nhật ký kiểm toán. | `admin` |

---

## 2. Chi tiết bộ Permissions của từng Vai trò mới

### 2.1. Khối Lâm sàng (tách từ `CLIN`)

- **`CLIN_DOCTOR`** *(Bác sĩ Lâm sàng)* — Lập, gửi, hủy y lệnh máu và theo dõi cấp phát.
  - `BLOOD_REQUEST_VIEW`, `BLOOD_REQUEST_EDIT`, `BLOOD_REQUEST_CANCEL`
  - `BLOOD_RETURN_VIEW`
- **`CLIN_NURSE`** *(Điều dưỡng Lâm sàng)* — Nhận bàn giao túi máu, xác nhận truyền máu và hoàn trả máu chưa dùng.
  - `BLOOD_REQUEST_VIEW`
  - `BLOOD_HANDOVER_EDIT`, `TRANSFUSION_EDIT`
  - `BLOOD_RETURN_VIEW`, `BLOOD_RETURN_EDIT`

### 2.2. Khối Tiếp nhận & Thu gom máu (tách từ `DON`)

- **`SCREENING_DOCTOR`** *(Bác sĩ Khám sàng lọc)* — Thẩm định tờ khai, khám lâm sàng và kết luận đủ điều kiện hiến máu.
  - `CAMPAIGN_VIEW`, `DONORS_VIEW`, `APPOINTMENTS_VIEW`
  - `SURVEY_VIEW`, `SURVEY_EDIT`
  - `SCREENING_VIEW`, `SCREENING_EDIT`, `SCREENING_APPROVE`
- **`PHLEBOTOMIST`** *(KTV Tiếp nhận & Lấy máu)* — Tiếp đón người hiến, đo sinh hiệu/test nhanh và thực hiện phiên thu gom máu.
  - `CAMPAIGN_VIEW`
  - `DONORS_VIEW`, `DONORS_EDIT`
  - `APPOINTMENTS_VIEW`, `APPOINTMENTS_EDIT`, `APPOINTMENTS_CANCEL`
  - `SURVEY_VIEW`, `SCREENING_VIEW`, `SCREENING_EDIT`
  - `SESSION_VIEW`, `SESSION_EDIT`

### 2.3. Khối Ngân hàng máu (tách từ `BBNK`)

- **`INVENTORY_TECH`** *(KTV Kho & Điều phối máu)* — Vận hành kho tủ lạnh, tiếp nhận máu, điều phối xuất lô, kiểm định hoàn trả và lập đề xuất hủy.
  - `CAMPAIGN_VIEW`, `CAMPAIGN_EDIT`
  - `DONORS_VIEW`, `SESSION_VIEW`
  - `INVENTORY_VIEW`, `INVENTORY_EDIT`
  - `DISPOSAL_VIEW`, `DISPOSAL_EDIT`
  - `BLOOD_REQUEST_VIEW`, `BLOOD_REQUEST_ALL_VIEW`, `BLOOD_REQUEST_APPROVE`
  - `BLOOD_RETURN_VIEW`, `BLOOD_RETURN_ALL_VIEW`, `BLOOD_RETURN_APPROVE`
- **`LAB_TECH`** *(KTV Xét nghiệm)* — Nhập kết quả xét nghiệm vi sinh (TTI) và định nhóm máu cho túi máu chờ xét nghiệm.
  - `INVENTORY_VIEW`
  - `LAB_VIEW`, `LAB_EDIT`
- **`PROCESSING_TECH`** *(KTV Điều chế chế phẩm)* — Điều chế phân tách máu toàn phần sang các chế phẩm máu.
  - `INVENTORY_VIEW`
  - `PROCESSING_VIEW`, `PROCESSING_EDIT`
- **`BB_HEAD`** *(Trưởng khoa / KTV trưởng NHM)* — Kiểm duyệt chuyên môn (Checker): duyệt XN, duyệt giải phóng kho, duyệt hủy, cấu hình y khoa và kiểm toán.
  - `CAMPAIGN_VIEW`
  - `INVENTORY_VIEW`, `INVENTORY_APPROVE`
  - `LAB_VIEW`, `LAB_APPROVE`
  - `PROCESSING_VIEW`
  - `DISPOSAL_VIEW`, `DISPOSAL_APPROVE`
  - `BLOOD_REQUEST_VIEW`, `BLOOD_REQUEST_ALL_VIEW`
  - `BLOOD_RETURN_VIEW`, `BLOOD_RETURN_ALL_VIEW`
  - `SYSTEM_CONFIG_EDIT`, `AUDIT_VIEW`

### 2.4. Khối Quản trị & Lãnh đạo (giữ nguyên)

- **`MGT`** *(Ban Giám đốc / Quản lý)* — Giám sát toàn viện, phê duyệt chiến dịch hiến máu và biên bản tiêu hủy.
  - `CAMPAIGN_VIEW`, `CAMPAIGN_APPROVE`, `CAMPAIGN_CANCEL`
  - `DONORS_VIEW`, `APPOINTMENTS_VIEW`, `SURVEY_VIEW`, `SCREENING_VIEW`, `SESSION_VIEW`
  - `INVENTORY_VIEW`, `LAB_VIEW`, `PROCESSING_VIEW`
  - `DISPOSAL_VIEW`, `DISPOSAL_APPROVE`
  - `BLOOD_REQUEST_VIEW`, `BLOOD_REQUEST_ALL_VIEW`
  - `BLOOD_RETURN_VIEW`, `BLOOD_RETURN_ALL_VIEW`
  - `AUDIT_VIEW`
- **`SYS`** *(Quản trị hệ thống — Khóa chỉnh sửa quyền trên UI)* — Quản trị người dùng, vai trò, cấu hình y khoa và nhật ký kiểm toán.
  - `USERS_VIEW`, `USERS_EDIT`
  - `ROLES_VIEW`, `ROLES_EDIT`
  - `SYSTEM_CONFIG_EDIT`, `AUDIT_VIEW`
