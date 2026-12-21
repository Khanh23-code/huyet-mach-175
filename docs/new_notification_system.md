# Hệ thống Thông báo Thời gian thực & Cảnh báo Khẩn cấp (Phase 4)

Hệ thống thông báo sử dụng **SignalR (`/hubs/notifications`)** để đẩy thông báo tức thì (`< 1 giây`) tới trình duyệt người nhận, kết hợp hàng đợi gửi **Email Outbox** (`notification_deliveries`) và cơ chế **Bắt buộc xác nhận tiếp nhận (`RequiresAck`)** cho các sự cố nguy cấp.

---

## 1. Các sự kiện kích hoạt Hộp đỏ "CẢNH BÁO KHẨN CẤP CẦN XÁC NHẬN" (`RequiresAck = true`)

Những sự kiện dưới đây sẽ lập tức bật **Modal cảnh báo màu đỏ không thể tự tắt** (không bấm nút `X`, `ESC` hay click ra ngoài để bỏ qua được), đồng thời **không bị nút "Đánh dấu tất cả đã đọc" xóa mất** cho đến khi người nhận bấm **"Xác nhận đã tiếp nhận"**:

| STT | Mã sự kiện (`NotificationType`) | Tình huống kích hoạt | Người nhận (Vai trò / Quyền) | Gửi Email | Trang xử lý (`ActionPath`) |
| :---: | :--- | :--- | :--- | :---: | :--- |
| 1 | **`BLOOD_REQUEST_SUBMITTED`** *(mức `EMERGENCY`)* | Bác sĩ Lâm sàng tạo & gửi (hoặc gửi từ nháp) một phiếu yêu cầu máu mức **Tối khẩn cấp (`EMERGENCY`)**. | Toàn bộ nhân sự có quyền `BLOOD_REQUEST_APPROVE` (**`INVENTORY_TECH`** - KTV Kho & Điều phối máu), trừ người tự lập phiếu. | Có | `/coordination/queue` |
| 2 | **`HANDOVER_SESSION_CREATED`** *(phiếu `EMERGENCY`)* | Ngân hàng máu chốt xuất lô bàn giao (`DISPATCHED`) cho một phiếu mức **Tối khẩn cấp (`EMERGENCY`)**, bắt đầu đếm ngược 3–5 phút chờ nhận. | **Bác sĩ lập phiếu (`DoctorId`)** + toàn bộ nhân sự có quyền `BLOOD_HANDOVER_EDIT` (**`CLIN_NURSE`** - Điều dưỡng Lâm sàng) **cùng khoa điều trị**. | Có | `/clinical/handovers/{sessionId}` |
| 3 | **`LAB_TEST_TTI_POSITIVE`** | KTV Xét nghiệm ghi nhận kết quả xét nghiệm **KHÔNG ĐẠT (`FAILED`)** — dương tính với `HIV`, `HBV`, `HCV`, Giang mai hoặc Kháng thể bất thường. Nội dung kèm **tọa độ tủ & ngăn lưu trữ** hiện tại của túi máu. | **`INVENTORY_TECH`** (KTV Kho & Điều phối, quyền `INVENTORY_EDIT`) và **`BB_HEAD`** (Trưởng khoa / KTV trưởng NHM). | Có | `/inventory/stock` |
| 4 | **`RESERVED_BAG_EXPIRED`** | Worker kiểm tra định kỳ phát hiện một hoặc nhiều túi máu đang **giữ chỗ (`RESERVED`)** cho phiếu yêu cầu bị hết hạn sử dụng và tự động hủy giữ chỗ (lùi phiếu về `PENDING` nếu cần). | **Bác sĩ lập phiếu (`DoctorId`)** và toàn bộ nhân sự có quyền `BLOOD_REQUEST_APPROVE` (**`INVENTORY_TECH`**). | Có | `/coordination/queue` |

> **Ghi chú mở rộng cho Phase 5–6:** Các sự kiện nguy cấp bổ sung ở Phase 5–6 (cấp phát tối khẩn `EMERGENCY_BYPASS`, bất đồng hòa hợp hồi cứu, tai biến truyền máu, sai lệch nhiệt độ tủ bảo quản) sẽ cắm trực tiếp vào cùng cơ chế hộp đỏ `RequiresAck = true` này.

---

## 2. Các sự kiện thông báo Real-time qua Chuông & SignalR (`RequiresAck = false`)

Những sự kiện tác nghiệp thường nhật sau vẫn đẩy **tức thì qua SignalR** (nhảy số chuông + hiện thông báo nổi góc trên bên phải), nhưng **không khóa màn hình bằng hộp đỏ** để tránh mỏi cảnh báo cho nhân viên y tế:

| Mã sự kiện (`NotificationType`) | Tình huống kích hoạt | Người nhận (Vai trò / Quyền) | Gửi Email | Trang xử lý |
| :--- | :--- | :--- | :---: | :--- |
| **`BLOOD_REQUEST_SUBMITTED`** *(Khẩn / Kế hoạch)* | Bác sĩ gửi phiếu yêu cầu máu mức `URGENT` hoặc `ROUTINE`. | Quyền `BLOOD_REQUEST_APPROVE` (**`INVENTORY_TECH`**). | Không | `/coordination/queue` |
| **`BLOOD_REQUEST_READY`** | Kho máu giữ chỗ đủ 100% số lượng yêu cầu, phiếu chuyển sang `READY`. | **Bác sĩ lập phiếu** + toàn bộ **`CLIN_NURSE`** (`BLOOD_HANDOVER_EDIT`) cùng khoa. | Không | `/clinical/requests` |
| **`HANDOVER_SESSION_CREATED`** *(Khẩn / Kế hoạch)* | Ngân hàng máu xuất lô bàn giao (`DISPATCHED`) cho phiếu `URGENT` hoặc `ROUTINE`. | **Bác sĩ lập phiếu** + toàn bộ **`CLIN_NURSE`** (`BLOOD_HANDOVER_EDIT`) cùng khoa. | Không | `/clinical/handovers/{sessionId}` |
| **`HANDOVER_SESSION_EXPIRED`** | Lô bàn giao quá hạn chờ (`PREPARING` / `DISPATCHED` -> `EXPIRED`), túi máu giữ nguyên `RESERVED`. | **Bác sĩ + `CLIN_NURSE` cùng khoa** VÀ **`INVENTORY_TECH`** (`BLOOD_REQUEST_APPROVE`). | Không | `/clinical/handovers` & `/coordination/handover` |
| **`BLOOD_RETURN_CREATED`** | Lâm sàng lập phiếu hoặc đóng lô hoàn trả túi máu chưa dùng. | Quyền `BLOOD_RETURN_APPROVE` (**`INVENTORY_TECH`**). | Không | `/inventory/returns` |
| **`BLOOD_DISPOSAL_PROPOSED`** | KTV Kho lập biên bản đề xuất tiêu hủy túi máu chờ duyệt. | Quyền `DISPOSAL_APPROVE` (**`BB_HEAD`**, **`MGT`**), trừ người tự lập. | Không | `/inventory/disposal-approvals` |
| **`INVENTORY_ZONE_RELOCATION_REQUIRED`** | Worker khóa túi hết hạn (`LOCKED`) vẫn đang nằm ở tủ `RELEASED`/`QUARANTINE`, cần chuyển sang `DISPOSAL_HOLD`. | Quyền `INVENTORY_EDIT` (**`INVENTORY_TECH`**). | Có | `/inventory/stock` |
| **`BLOOD_BAG_EXPIRING_SOON`** | Worker quét mỗi 4 giờ phát hiện túi `AVAILABLE` cận hạn (`PLT <= 48 giờ`, `PRBC/WB <= 7 ngày`) — gom 1 thông báo/ngày. | **`INVENTORY_TECH`** và **`BB_HEAD`**. | Có | `/inventory/expiring` |

---

## 3. Quy tắc vận hành & Bảo vệ Cảnh báo Khẩn
1. **Không thể bỏ qua bằng "Đọc tất cả":** API `PATCH /api/notifications/read-all` bỏ qua mọi bản ghi có `requires_ack = TRUE AND acknowledged_at IS NULL`.
2. **Bắt buộc xác nhận rõ ràng:** API `PATCH /api/notifications/{id}/read` trả `409 Conflict` nếu cố đánh dấu đọc trực tiếp cảnh báo khẩn chưa xác nhận; người nhận phải gọi `POST /api/notifications/{id}/acknowledge` (bấm nút **"Xác nhận đã tiếp nhận"** trên hộp đỏ hoặc Trung tâm thông báo).
3. **Truy vết người xác nhận:** Hệ thống lưu `acknowledged_at` và `acknowledged_by` vào bảng `notification` để phục vụ kiểm toán.
4. **Giám sát & Gửi lại Email lỗi:** Quản trị / Trưởng khoa (`AUDIT_VIEW`) có thể tra cứu `GET /api/notifications/deliveries` và xếp gửi lại email lỗi qua `POST /api/notifications/deliveries/{deliveryId}/retry`.
