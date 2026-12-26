# ĐÁNH GIÁ MỨC ĐỘ ẢNH HƯỞNG (BLAST RADIUS) & LỘ TRÌNH SỬA LỖI (FIX PLAN)

* **Ngày lập kế hoạch:** 03/12/2026
* **Nguồn đầu vào:** 5 báo cáo kiểm toán trong [`docs/audit/`](../audit/)
* **Mục tiêu cốt lõi:** Phân tách toàn bộ 145+ phát hiện (`18` mục lõi ở `01-core-state.md` + `127` mã lỗi `DON`/`INV`/`CLIN`/`XC`) thành **6 gói sửa lỗi tuần tự từ ít ảnh hưởng nhất đến ảnh hưởng toàn hệ thống nhất**. Tuyệt đối tránh sửa đồng loạt gây gãy EF Core Migration, gãy State Machine, lỗi `403 Forbidden` dây chuyền hoặc hỏng hợp đồng FE–BE (đặc biệt khi repo hiện **chưa có project test tự động**).

---

## 1. TẠI SAO SỬA MỘT LẦN SẼ VỠ HỆ THỐNG?

Qua đối chiếu mã nguồn (`src/` và `client/`), có **4 điểm nổ dây chuyền** nếu sửa đồng thời:

1. **Chưa có Automated Test Suite:** Trong giải pháp chỉ có 8 project ứng dụng (`Api`, `SharedKernel`, 6 `Modules.*`) và frontend `client/` (`tsc -b && vite build`, `oxlint`), chưa có xUnit/Vitest. Mọi thay đổi phá vỡ contract đều không được bắt tự động nếu không chia nhỏ từng bước kiểm chứng.
2. **`BagStatus` là trục xương sống của cả 3 module nghiệp vụ + Background Workers:** Đổi tên/bổ sung từ 10 lên 17 giá trị trong [`Enums.cs`](../../src/HuyetMach175.SharedKernel/Data/Enums/Enums.cs#L84-L96) và đảo thứ tự Điều chế (`PROCESSING`) ↔ Xét nghiệm (`LAB`) ngay lập tức làm gãy toàn bộ LINQ queries, `BloodBagTransitionRules`, `BloodBagExpirationWorker`, `BloodReturnProcessing`, `BloodHandoversService` và giao diện FE.
3. **RBAC + SoD chạm mọi endpoint và startup seeder:** [`Program.cs`](../../src/HuyetMach175.Api/Program.cs#L165) chạy `DbInitializer.SeedAsync()` mỗi lần khởi động và [`AuthSeeder.cs`](../../src/HuyetMach175.SharedKernel/Data/Seeders/AuthSeeder.cs#L175-L201) đang xóa sạch custom permission. Nếu tách 5 role thành 8+ role và bật SoD (`Approver != Maker`) trước khi cập nhật `AuthSeeder`, Controller attributes, FE `routeConfig.tsx` và tài khoản test, toàn bộ hệ thống sẽ tắc nghẽn `403`.
4. **Dữ liệu thiếu khóa ngoại nền tảng (`DIN`, `BagLot`, `Patient`, `Crossmatch`, `TransfusionRecord`):** Truy vết 2 chiều và Lookback 12 tháng phụ thuộc các bảng mới; nếu làm trước khi ổn định schema mở rộng sẽ phải viết lại toàn bộ query.

---

## 2. ĐÁNH GIÁ MỨC ĐỘ ẢNH HƯỞNG CỦA TỪNG FILE TRONG `docs/audit/`

| File kiểm toán | Quy mô phát hiện | Mức ảnh hưởng hệ thống | Phạm vi lan tỏa (Blast Radius) | Rủi ro lớn nhất nếu sửa vội |
| :--- | :---: | :---: | :--- | :--- |
| [`01-core-state.md`](../audit/01-core-state.md) | 8 `P0`, 6 `P1`, 4 `P2`, 7 xung đột tài liệu | **CẤP 5 — CỰC CAO (Toàn hệ thống)** | Chạm `SharedKernel` (`Enums`, 30 `Entities`, `Configurations`, `Migrations`, `BloodComponentStorageRules`), toàn bộ `Modules.*` và toàn bộ `client/src/features/*`. | Đổi `BagStatus` (10→17) hoặc nullable `BloodType`/`RhFactor` một phát sẽ làm vỡ biên dịch & runtime trên cả BE lẫn FE, lỗi dữ liệu cũ trong DB. |
| [`02d-cross-cutting.md`](../audit/02d-cross-cutting.md) | 12 `P0`, 9 `P1`, 6 `P2` (**27 mã**) | **CẤP 4–5 — RẤT CAO (Xuyên suốt ngang)** | Chạm `Auth`, `Audit`, `Notifications`, `SharedKernel/Authorization`, toàn bộ 22 Controllers, `AuthSeeder`, `routeConfig.tsx`, và chuỗi Traceability/Lookback. | Tách role & bật SoD trước khi có role mới sẽ khóa cứng mọi luồng E2E; sửa `AuthSeeder` sai làm mất quyền đăng nhập/admin. |
| [`02b-inventory.md`](../audit/02b-inventory.md) | 11 `P0`, 12 `P1`, 9 `P2` (**32 mã**) | **CẤP 3–4 — CAO (Liên module Kho ↔ Tiếp nhận ↔ Lâm sàng)** | Chạm `Modules.Inventory`, `BloodComponentStorageRules`, `InventorySeeder`, `BloodBagExpirationWorker`, `OfflineQueue`, và cắt trực tiếp sang `Donation` (đầu vào) & `Clinical` (xuất/trả/hết hạn). | Đảo quy trình Điều chế–Xét nghiệm (`INV-P0-01`) hoặc siết `BloodBagTransitionRules` (`INV-P0-05`) mà chưa sửa `BloodReturns`/`BloodHandovers`/`Donation` sẽ làm tắc toàn bộ vòng đời túi máu. |
| [`02c-clinical.md`](../audit/02c-clinical.md) | 12 `P0`, 12 `P1`, 8 `P2` (**32 mã**) | **CẤP 3 — TRUNG BÌNH–CAO (Đầu cuối Lâm sàng & Điều phối)** | Chủ yếu nằm trong `Modules.Clinical` + `features/{clinical,coordination}`, nhưng phụ thuộc `BloodBag.Status`, `BloodAllocation`, `BloodCompatibilityRules` và `BloodReturn` (giao với `Inventory`). | Bật `EMERGENCY_BYPASS`, `Crossmatch 3 môi trường`, `TRANSFUSING` 2 pha ngay lập tức đòi hỏi bảng mới + migration + đổi màn hình điều phối & lâm sàng đồng bộ. |
| [`02a-donation.md`](../audit/02a-donation.md) | 12 `P0`, 13 `P1`, 11 `P2` (**36 mã**) | **CẤP 2 — TRUNG BÌNH–THẤP (Cô lập nhất ở Giai đoạn 1)** | Phần lớn lỗi nằm gọn trong `Modules.Donation` và 6 thư mục FE của Donation; chỉ có 4 điểm chạm ra ngoài (`medical.ts`, `AuthSeeder`, `BagLot`/`DIN`, `BagStatus` khởi tạo). | Sửa `DON-P0-06`/`07`/`P1-03` (ISBT 128 `DIN`, `BagLot`, `ASSIGNED_FOR_COLLECTION`/`COLLECTING`) quá sớm sẽ lệch đầu vào của `Inventory` nếu `Inventory` chưa sẵn sàng nhận. |

> **Kết luận chiến lược:** Không sửa theo thứ tự file `01 → 02a → 02b → 02c → 02d`. Thay vào đó, **cắt ngang 5 file theo 6 lớp ảnh hưởng (Wave 1 → Wave 6)** như sơ đồ dưới đây.

---

## 3. LỘ TRÌNH 6 PHẦN TỪ ÍT ẢNH HƯỞNG ĐẾN ẢNH HƯỞNG HỆ THỐNG NHẤT

```
[Phần 1: Ít ảnh hưởng nhất]  01-low-impact-local-bugs.md
   │  Cục bộ UI/BE, không đổi DB, không đụng luồng chéo (39 mục)
   ▼
[Phần 2: Nội bộ module]       02-single-module-guards-and-concurrency.md
   │  State-Guard trên 10 status cũ, chống Race Condition, sửa Workers, Dual-Log (26 mục)
   ▼
[Phần 3: Liên module nhẹ]     03-cross-module-rules-and-offline.md
   │  Ngưỡng nhiệt độ TT26, Ma trận tương thích, OfflineQueue, Modules.Audit + DB trigger (16 mục)
   ▼
[Phần 4: Xuyên suốt Auth/Noti] 04-rbac-sod-and-notifications.md
   │  Sửa AuthSeeder, tách 8+ role & SoD toàn viện, SignalR & Cảnh báo khẩn (12 mục)
   ▼
[Phần 4.1: Chuẩn hóa thể tích] 04.1-volume-based-allocation-and-handover-audit.md
   │  Dual-log bàn giao, sort hàng đợi mới nhất, yêu cầu/cấp phát theo ml với 3 tầng ràng buộc
   ▼
[Phần 5: Mở rộng DB (Additive)] 05-additive-schema-and-clinical-workflows.md
   │  Thêm bảng/cột mới (không phá cũ): BagLot, Malaria/NAT, Patient, Crossmatch, Transfusion, Reaction (20 mục)
   ▼
[Phần 6: Đại phẫu lõi]        06-core-state-machine-isbt128-and-traceability.md
      17 BagStatus, Đảo chiều Điều chế–XN 6-8h, Nhãn ISBT 128, Cascade Block, Truy vết 2 chiều & Lookback (15 mục)
```

---

## 4. DANH MỤC CÁC FILE FIX-PLAN & NGUYÊN TẮC VẬN HÀNH

| Phần | File kế hoạch | Blast Radius | Có EF Migration? | Điều kiện tiên quyết để qua bước kế |
| :---: | :--- | :---: | :---: | :--- |
| **1** | [`01-low-impact-local-bugs.md`](./01-low-impact-local-bugs.md) | **Cấp 1** (Cục bộ 1–2 file) | Không | `dotnet build`, `npm run build`, `npm run lint` xanh; kiểm tra các màn hình bị fix (`Truyền máu`, `Tủa lạnh`, `operatingDays`, `Login`). |
| **2** | [`02-single-module-guards-and-concurrency.md`](./02-single-module-guards-and-concurrency.md) | **Cấp 2** (Nội bộ module) | Rất nhẹ (Index / `xmin` / `CANCELLED` enum) | Test không còn HTTP 500 khi `Reject` phiếu, không mở khóa được túi TTI+/`PROCESSED`, Worker chạy không đụng `ISSUED`, log ghi đủ 2 bảng. |
| **3** | [`03-cross-module-rules-and-offline.md`](./03-cross-module-rules-and-offline.md) | **Cấp 3** (SharedKernel & Cross-module) | Nhẹ (`Audit` `MaxLength(1000)` + trigger) | `BloodComponentStorageRules` đạt `2–6°C`/`≤ -25°C`; `BloodCompatibilityRules` đúng PLT/Rh; `OfflineQueue` cô lập theo `userId`; trang `audit-logs` hoạt động. |
| **4** | [`04-rbac-sod-and-notifications.md`](./04-rbac-sod-and-notifications.md) | **Cấp 4** (Toàn hệ thống ngang) | Trung bình (`IsSystem`, `RequiresAck`) | Toàn bộ role mới đăng nhập chạy thông E2E không kẹt `403`; SoD chặn được tự duyệt; SignalR & Email notification bắn đúng đối tượng. |
| **4.1** | [`04.1-volume-based-allocation-and-handover-audit.md`](./04.1-volume-based-allocation-and-handover-audit.md) | **Cấp 3** (Clinical ↔ Inventory ↔ Audit) | Nhẹ (`requested_volume_ml`, `allocated_volume_ml`, bỏ CHECK đếm túi) | Truy vết đủ KTV xuất + Điều dưỡng nhận; hàng đợi mặc định mới nhất; kê đơn & điều phối theo `ml` với 3 tầng ràng buộc, không vỡ phiếu cũ sau backfill. |
| **5** | [`05-additive-schema-and-clinical-workflows.md`](./05-additive-schema-and-clinical-workflows.md) | **Cấp 4–5** (Additive Schema) | Lớn (Bảng & cột mới, tương thích ngược) | Migration chạy thuận trên DB đang có dữ liệu; API & UI mới cho `BagLot`, `Malaria/NAT`, `Patient`, `Crossmatch`, `Transfusion`, `Return temp` chạy song song an toàn. |
| **6** | [`06-core-state-machine-isbt128-and-traceability.md`](./06-core-state-machine-isbt128-and-traceability.md) | **Cấp 5** (Breaking Core Refactor) | Lớn (Data migration 10→17 `BagStatus`) | Migrate toàn bộ túi cũ sang 17 trạng thái sạch; kiểm tra toàn luồng ISBT 128 → Tách 6–8h → XN → Duyệt → Xuất → Truyền 2 pha → Tai biến → Truy vết & Lookback. |

### Quy tắc vàng khi triển khai từng phần
1. **Mỗi Phần = 1 nhánh Git / 1 PR riêng** (hoặc tách thành các PR nhỏ theo nhóm trong Phần đó). Không chuyển sang Phần kế tiếp khi Phần hiện tại chưa pass Build + Smoke Test tay.
2. **Đọc kỹ mục "Điểm giao thoa" trước khi sửa:** Một số mã lỗi (như `DON-P0-06`, `INV-P0-02`, `CLIN-P0-09`) được tách làm 2 bước: vá phần an toàn ngay ở Phần 1–2 và hoàn thiện phần đổi schema ở Phần 5–6 — tránh đụng cấu trúc bảng khi chưa tới lượt.
3. **Chuẩn bị trước 1 bộ Smoke Test Checklist** (đặc biệt cho Phần 4 RBAC và Phần 6 State Machine) vì hiện tại dự án chưa có Automated Tests.
