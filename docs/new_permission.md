# Danh mục Quyền hạn (Permissions) chuẩn hóa Phase 4

Toàn bộ danh mục quyền tuân thủ 100% quy ước **`[MODULE]_[ACTION]`** với 4 loại thao tác (`VIEW`, `EDIT`, `APPROVE`, `CANCEL`) để giữ nguyên cấu trúc 4 cột của `PermissionMatrix` và đồng bộ 1-1 giữa BE (`AuthSeeder`, `[HasPermission]`) và FE (`permissions.ts`, `routeConfig.tsx`).

---

## 1. 6 Quyền mới bổ sung & 1 Quyền được kích hoạt ở Phase 4

| Mã quyền (`PermissionCode`) | Module (`ModuleCode`) | Thao tác (`ActionType`) | Trạng thái | Mô tả ngắn chức năng | Vai trò mặc định được gán |
| :--- | :--- | :---: | :---: | :--- | :--- |
| **`SCREENING_APPROVE`** | `SCREENING` | `APPROVE` | Mới | Bác sĩ kết luận đạt / tạm hoãn / không đạt khám sàng lọc hiến máu. | `SCREENING_DOCTOR` |
| **`LAB_APPROVE`** | `LAB` | `APPROVE` | Mới | Trưởng khoa / KTV trưởng phê duyệt kết quả xét nghiệm túi máu (Maker–Checker). | `BB_HEAD` |
| **`INVENTORY_APPROVE`** | `INVENTORY` | `APPROVE` | Mới | Trưởng khoa / KTV trưởng duyệt giải phóng túi máu đạt chuẩn vào kho sẵn sàng (`AVAILABLE`). | `BB_HEAD` |
| **`SYSTEM_CONFIG_EDIT`** | `SYSTEM_CONFIG` | `EDIT` | Mới | Chỉnh sửa cấu hình danh mục chế phẩm y khoa (hạn dùng, dải nhiệt độ, quy tắc hoàn trả — tách khỏi `INVENTORY_EDIT`). | `BB_HEAD`, `SYS` |
| **`BLOOD_HANDOVER_EDIT`** | `BLOOD_HANDOVER` | `EDIT` | Mới | Điều dưỡng lâm sàng quét và xác nhận tiếp nhận lô túi máu bàn giao từ Ngân hàng máu (tách khỏi `BLOOD_REQUEST_EDIT`). | `CLIN_NURSE` |
| **`TRANSFUSION_EDIT`** | `TRANSFUSION` | `EDIT` | Mới | Điều dưỡng lâm sàng quét đối chiếu và xác nhận bắt đầu truyền máu tại giường (tách khỏi `BLOOD_REQUEST_EDIT`). | `CLIN_NURSE` |
| **`BLOOD_REQUEST_CANCEL`** | `BLOOD_REQUEST` | `CANCEL` | Kích hoạt API | Bác sĩ chủ phiếu hủy y lệnh máu đang ở trạng thái `DRAFT` hoặc `PENDING` (`POST /api/blood-requests/{id}/cancel`). | `CLIN_DOCTOR` |

---

## 2. Toàn bộ Danh mục Permissions hiện hành của Hệ thống (44 quyền)

### Đợt hiến máu (`CAMPAIGN`)
- `CAMPAIGN_VIEW`: Xem danh sách, lịch slot và tổng kết đợt hiến máu.
- `CAMPAIGN_EDIT`: Tạo, chỉnh sửa, gửi duyệt đợt hiến máu và import danh sách người hiến.
- `CAMPAIGN_APPROVE`: Phê duyệt đơn đề xuất đợt hiến máu.
- `CAMPAIGN_CANCEL`: Từ chối / hủy đơn đề xuất đợt hiến máu.

### Tiếp nhận & Khám sàng lọc (`DONORS`, `APPOINTMENTS`, `SURVEY`, `SCREENING`, `SESSIONS`)
- `DONORS_VIEW`: Tra cứu thông tin hồ sơ người hiến máu.
- `DONORS_EDIT`: Tạo mới và cập nhật thông tin người hiến máu.
- `APPOINTMENTS_VIEW`: Xem hàng chờ và chi tiết lịch hẹn hiến máu.
- `APPOINTMENTS_EDIT`: Đăng ký lịch hẹn, tiếp nhận walk-in và check-in người hiến.
- `APPOINTMENTS_CANCEL`: Hủy lịch hẹn khi người hiến không đến.
- `SURVEY_VIEW`: Xem bảng hỏi tiền sử sức khỏe của người hiến máu.
- `SURVEY_EDIT`: Nhập hoặc duyệt bảng hỏi tiền sử sức khỏe.
- `SCREENING_VIEW`: Xem hàng chờ và hồ sơ khám lâm sàng sàng lọc.
- `SCREENING_EDIT`: Nhập chỉ số sinh hiệu và kết quả test nhanh sàng lọc.
- `SCREENING_APPROVE` *(Mới)*: Bác sĩ kết luận đạt / tạm hoãn / không đạt khám sàng lọc.
- `SESSION_VIEW`: Xem danh sách và chi tiết phiên lấy máu.
- `SESSION_EDIT`: Thực hiện thu gom máu và đóng phiên lấy máu.

### Túi máu, Xét nghiệm, Điều chế & Tiêu hủy (`INVENTORY`, `LAB`, `PROCESSING`, `DISPOSAL`)
- `INVENTORY_VIEW`: Xem tồn kho túi máu, quét tra cứu, cảnh báo cận hạn và danh sách tủ lưu trữ.
- `INVENTORY_EDIT`: Tiếp nhận túi máu nội/ngoại viện, điều chuyển tủ, quản lý tủ lưu trữ và chuyển trạng thái túi.
- `INVENTORY_APPROVE` *(Mới)*: Phê duyệt giải phóng túi máu vào kho sẵn sàng (`AVAILABLE`).
- `LAB_VIEW`: Xem hàng chờ và lịch sử kết quả xét nghiệm túi máu.
- `LAB_EDIT`: Ghi nhận kết quả xét nghiệm vi sinh (TTI) và định nhóm máu.
- `LAB_APPROVE` *(Mới)*: Phê duyệt kết quả xét nghiệm túi máu.
- `PROCESSING_VIEW`: Xem hàng chờ điều chế tách thành phần máu.
- `PROCESSING_EDIT`: Thực hiện phân tách túi máu toàn phần thành các chế phẩm con.
- `DISPOSAL_VIEW`: Xem danh sách, ứng viên và chi tiết phiếu tiêu hủy túi máu.
- `DISPOSAL_EDIT`: Lập đề xuất tiêu hủy, rút phiếu chờ duyệt và thực thi tiêu hủy sau khi được duyệt.
- `DISPOSAL_APPROVE`: Phê duyệt hoặc từ chối biên bản đề xuất tiêu hủy túi máu.

### Lâm sàng, Điều phối & Hoàn trả (`BLOOD_REQUEST`, `BLOOD_REQUEST_ALL`, `BLOOD_HANDOVER`, `TRANSFUSION`, `BLOOD_RETURN`, `BLOOD_RETURN_ALL`)
- `BLOOD_REQUEST_VIEW`: Xem danh sách và chi tiết phiếu yêu cầu máu (theo phạm vi khoa nếu không có quyền toàn viện).
- `BLOOD_REQUEST_ALL_VIEW`: Xem phiếu yêu cầu và lô bàn giao máu trên phạm vi toàn viện.
- `BLOOD_REQUEST_EDIT`: Bác sĩ tạo, chỉnh sửa nháp và gửi chính thức phiếu yêu cầu máu.
- `BLOOD_REQUEST_APPROVE`: Ngân hàng máu thẩm định, giữ chỗ túi máu, mở/xuất lô bàn giao và từ chối phiếu yêu cầu.
- `BLOOD_REQUEST_CANCEL`: Bác sĩ hủy phiếu yêu cầu máu đang ở trạng thái `DRAFT` hoặc `PENDING`.
- `BLOOD_HANDOVER_EDIT` *(Mới)*: Điều dưỡng xác nhận tiếp nhận lô túi máu bàn giao tại khoa lâm sàng.
- `TRANSFUSION_EDIT` *(Mới)*: Điều dưỡng quét đối chiếu và xác nhận bắt đầu truyền máu tại giường.
- `BLOOD_RETURN_VIEW`: Xem danh sách và chi tiết phiếu / lô hoàn trả máu.
- `BLOOD_RETURN_ALL_VIEW`: Xem phiếu và lô hoàn trả máu trên phạm vi toàn viện.
- `BLOOD_RETURN_EDIT`: Điều dưỡng lập phiếu, hủy phiếu và đóng lô hoàn trả túi máu chưa dùng.
- `BLOOD_RETURN_APPROVE`: Ngân hàng máu tiếp nhận lô hoàn trả và kiểm định tái nhập kho hoặc chuyển hủy.

### Cấu hình Y khoa & Quản trị Hệ thống (`SYSTEM_CONFIG`, `USERS`, `ROLES`, `AUDIT`)
- `SYSTEM_CONFIG_EDIT` *(Mới)*: Chỉnh sửa cấu hình hạn dùng, dải nhiệt độ và quy tắc hoàn trả chế phẩm máu.
- `USERS_VIEW`: Xem danh sách tài khoản nhân viên và danh mục khoa/phòng.
- `USERS_EDIT`: Tạo mới, chỉnh sửa, khóa/mở khóa và gán vai trò cho tài khoản nhân viên.
- `ROLES_VIEW`: Xem danh sách vai trò và ma trận phân quyền.
- `ROLES_EDIT`: Tạo mới, chỉnh sửa vai trò và cập nhật phân quyền cho vai trò.
- `AUDIT_VIEW`: Tra cứu, lọc và xuất CSV nhật ký kiểm toán hệ thống và vòng đời túi máu.
