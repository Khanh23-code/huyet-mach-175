# TÀI LIỆU ĐẶC TẢ NGHIỆP VỤ QUẢN LÝ NGÂN HÀNG MÁU BỆNH VIỆN (BBIS)

* **Cơ sở pháp lý & Tiêu chuẩn áp dụng:** Thông tư 26/2013/TT-BYT của Bộ Y tế (Hướng dẫn hoạt động truyền máu) và chuẩn định danh quốc tế ISBT 128.
* **Phạm vi nghiệp vụ:** Khép kín từ khâu tổ chức hiến máu toàn phần, tiếp nhận máu nguồn ngoài, điều chế chế phẩm, xét nghiệm sàng lọc, lưu trữ kho máu, dự trù – cấp phát lâm sàng, truyền máu tại giường bệnh đến cảnh giác truyền máu (Hemovigilance) và truy xuất nguồn gốc hai chiều.
* **Giới hạn phạm vi phiên bản hiện tại:**
  * Hỗ trợ đầy đủ luồng **hiến máu toàn phần** (khoảng cách tối thiểu 12 tuần) và **nhập chế phẩm máu từ nguồn ngoài** (Viện/Trung tâm Huyết học – Truyền máu). Quy trình hiến gạn tách thành phần máu tự động (Apheresis — khoảng cách 2 tuần) nằm ngoài phạm vi phiên bản hiện tại và là hướng mở rộng về sau.
  * **Nguyên tắc Dự phòng Thủ công (Manual Fallback):** Hệ thống thiết kế sẵn giao diện tích hợp với HIS, LIS, máy lắc cân và cảm biến nhiệt độ IoT; tuy nhiên ở chế độ vận hành độc lập hoặc khi mất kết nối thiết bị/mạng, hệ thống **bắt buộc cho phép nhập liệu thủ công có kiểm soát** (kèm xác thực đối chiếu kép 2 nhân viên đối với các bước trọng yếu như kết quả nhóm máu, TTI và xuất kho) để không làm gián đoạn cấp cứu.

---

## PHẦN 1: QUY TRÌNH NGHIỆP VỤ END-TO-END (4 GIAI ĐOẠN)

### 1.1. Giai đoạn 1: Tổ chức hiến máu & Thu thập máu toàn phần

| Bước thực hiện | Bộ phận/Vai trò thực hiện | Hành động chi tiết | Dữ liệu đầu vào/đầu ra | Điều kiện chuyển bước |
| :--- | :--- | :--- | :--- | :--- |
| **1.1. Lập kế hoạch đợt hiến máu** | Quản lý Khoa Huyết học - Truyền máu / Tổ công tác xã hội | Thiết lập thông tin đợt hiến máu (cố định tại bệnh viện hoặc lưu động), phân bổ khung giờ (slots), dự trù số lượng lô túi máu vật tư (`Bag_Lot_Number`), vật tư tiêu hao, nhân sự và thiết bị dây chuyền lạnh. | **Đầu vào:** Kế hoạch dự trữ máu.<br>**Đầu ra:** Mã đợt hiến máu (`Campaign_ID`), danh sách nhân sự, lô túi vật tư cấp phát. | Kế hoạch được lãnh đạo khoa phê duyệt trên hệ thống. |
| **1.2. Tiếp nhận & Đăng ký thông tin** | Nhân viên tiếp đón / Điều dưỡng | Kiểm tra giấy tờ tùy thân (CCCD/VNeID), tra cứu lịch sử hiến máu trên hệ thống (khoảng cách tối thiểu giữa 2 lần hiến máu toàn phần là **12 tuần** / 84 ngày). Hướng dẫn người hiến điền Phiếu đăng ký và Bảng câu hỏi sàng lọc hành vi nguy cơ. | **Đầu vào:** Thông tin CCCD, Phiếu đăng ký.<br>**Đầu ra:** Hồ sơ người hiến (`Donor_ID`), Phiếu đăng ký điện tử. | Người hiến đủ tuổi (**18 đến 60 tuổi**), không vi phạm khoảng cách hiến máu, không thuộc diện cấm hiến vĩnh viễn và hoàn thành khai báo y tế. |
| **1.3. Khám lâm sàng & Tư vấn** | Bác sĩ khám sàng lọc | Đo mạch, huyết áp, nhiệt độ, cân nặng. Khai thác tiền sử bệnh lý, dùng thuốc, phẫu thuật, xăm trổ, tiêm vắc-xin, yếu tố dịch tễ. Tư vấn nguy cơ lây truyền qua đường máu. Chỉ định thể tích máu hiến phù hợp cân nặng ($250\text{ ml}$, $350\text{ ml}$ hoặc $450\text{ ml}$; **không vượt quá $9\text{ ml/kg}$ cân nặng**). | **Đầu vào:** Hồ sơ người hiến, chỉ số sinh tồn.<br>**Đầu ra:** Kết luận khám sàng lọc (`Đạt` / `Tạm hoãn` + ngày hết hạn hoãn / `Loại trừ vĩnh viễn`), chỉ định thể tích lấy máu. | Cân nặng $\ge 42\text{ kg}$ (nữ) hoặc $\ge 45\text{ kg}$ (nam); mạch $60 - 90\text{ lần/phút}$; huyết áp tâm thu $100 - 140\text{ mmHg}$, tâm trương $60 - 90\text{ mmHg}$; bác sĩ ký xác nhận đạt trên hệ thống. |
| **1.4. Xét nghiệm sàng lọc nhanh trước hiến** | KTV xét nghiệm tại chỗ | Lấy máu mao mạch đầu ngón tay để định lượng nồng độ Hemoglobin ($\text{Hb}$). Thực hiện test nhanh kháng nguyên bề mặt viêm gan B ($\text{HBsAg}$) theo cấu hình quy định của bệnh viện (có thể bật/tắt bắt buộc tùy cơ sở) và định nhóm máu $\text{ABO}$ sơ bộ nếu người hiến chưa có dữ liệu nhóm máu. | **Đầu vào:** Mẫu máu mao mạch.<br>**Đầu ra:** Chỉ số $\text{Hb}$ ($\text{g/L}$), kết quả test nhanh $\text{HBsAg}$ (nếu bật), nhóm máu $\text{ABO}$ sơ bộ. | $\text{Hb} \ge 120\text{ g/L}$ (nếu hiến $\ge 350\text{ ml}$ yêu cầu $\text{Hb} \ge 125\text{ g/L}$) và test nhanh $\text{HBsAg}$ âm tính (nếu có thực hiện). |
| **1.5. Cấp phát túi máu & Gán mã định danh** | Điều dưỡng lấy máu | Chọn loại túi phù hợp mục đích điều chế (túi đơn, đôi, ba, bốn có CPD/CPDA-1 và SAGM) từ **Lô vật tư (`Bag_Lot_Number`)** còn hạn dùng. Khởi tạo bản ghi túi máu cá thể trên hệ thống ở trạng thái `ASSIGNED_FOR_COLLECTION`. In bộ nhãn mã vạch định danh duy nhất (`DIN` — Nhãn tạm thời) dán đồng bộ lên túi chính, túi vệ tinh, ống mẫu xét nghiệm và phiếu hiến máu. | **Đầu vào:** Chỉ định thể tích, `Bag_Lot_Number`, `Donor_ID`.<br>**Đầu ra:** Mã túi máu (`DIN`), bản ghi túi máu gắn với `Donor_ID` và `Bag_Lot_Number`. | Mã vạch trên túi chính, túi phụ, ống nghiệm và phiếu hiến máu khớp nhau $100\%$ qua thao tác quét kiểm tra; lô vật tư còn hạn dùng. |
| **1.6. Lấy máu toàn phần & Thu thập ống mẫu** | Điều dưỡng lấy máu | Đặt túi máu lên máy lắc cân (hoặc theo dõi thời gian thủ công). Sát khuẩn vùng tĩnh mạch 2 bước (cồn $70^\circ$ và Iod/Chlorhexidine). Chọc kim lấy máu, chuyển trạng thái `COLLECTING`. Theo dõi tốc độ chảy (thời gian lấy máu chuẩn **$\le 12$ phút** để đủ chất lượng tách tiểu cầu/yếu tố đông máu; **$> 15$ phút** không dùng điều chế tiểu cầu/FFP hoặc hủy nếu đông dây). Dẫn máu từ túi phụ (diversion pouch) vào 2–3 ống nghiệm xét nghiệm sàng lọc, hàn kín dây, tháo kim. | **Đầu vào:** Túi máu đã gán `DIN`.<br>**Đầu ra:** Túi máu toàn phần (`Whole_Blood_Bag`), 2–3 ống mẫu xét nghiệm, thể tích thực tế và thời gian lấy máu. | Thể tích thu được trong sai số $\pm 10\%$ so với chỉ định, ống mẫu không đông/tan máu, dây túi hàn kín an toàn. |
| **1.7. Chăm sóc sau hiến & Bảo quản tạm thời** | Điều dưỡng chăm sóc / Hậu cần | Hướng dẫn người hiến nghỉ ngơi tối thiểu 10–15 phút, theo dõi phản ứng sau hiến (choáng, tụt huyết áp). Cấp Giấy chứng nhận hiến máu tình nguyện. Đưa túi máu vào thùng lạnh chuyên dụng có theo dõi nhiệt độ: $2^\circ\text{C} - 6^\circ\text{C}$ (nếu chỉ điều chế hồng cầu) hoặc $20^\circ\text{C} - 24^\circ\text{C}$ (nếu điều chế tiểu cầu trong 6–8 giờ). | **Đầu vào:** Túi máu đã lấy, dữ liệu người hiến.<br>**Đầu ra:** Giấy chứng nhận hiến máu, nhật ký nhiệt độ bảo quản tạm thời. | Người hiến sinh hiệu ổn định; túi máu bảo quản đúng dải nhiệt độ quy định. |
| **1.8. Vận chuyển & Bàn giao về Khoa Huyết học** | Nhân viên vận chuyển / KTV tiếp nhận | Vận chuyển thùng túi máu và giá ống mẫu về Khoa Huyết học - Truyền máu. Kiểm đếm số lượng túi, ống mẫu, phiếu hiến máu và kiểm tra nhiệt độ vận chuyển. Ký biên bản bàn giao. | **Đầu vào:** Thùng túi máu, ống mẫu, phiếu hiến máu.<br>**Đầu ra:** Biên bản bàn giao điện tử/bản giấy. | Số lượng thực tế khớp hệ thống và nhiệt độ vận chuyển không vượt ngưỡng. |

---

### 1.2. Giai đoạn 2: Sàng lọc xét nghiệm, Điều chế & Nhập máu nguồn ngoài

#### A. Bảng luồng nghiệp vụ Giai đoạn 2 (Máu thu thập nội bộ)

| Bước thực hiện | Bộ phận/Vai trò thực hiện | Hành động chi tiết | Dữ liệu đầu vào/đầu ra | Điều kiện chuyển bước |
| :--- | :--- | :--- | :--- | :--- |
| **2.1. Tiếp nhận máu thô & Cách ly kiểm dịch** | KTV Tiếp nhận & Điều chế | Quét mã vạch từng túi máu toàn phần và ống mẫu tương ứng. Kiểm tra ngoại quan (nguyên vẹn, màu sắc, không cục máu đông, không rò rỉ). Đưa vào khu vực cách ly chờ xét nghiệm (Quarantine). | **Đầu vào:** Túi máu toàn phần, ống mẫu.<br>**Đầu ra:** Trạng thái `COLLECTED_QUARANTINED`. | Mã vạch túi máu và ống mẫu trùng khớp, đạt tiêu chuẩn ngoại quan. |
| **2.2. Điều chế tách chiết chế phẩm máu** | KTV Điều chế | Cân bằng trọng lượng túi máu, ly tâm lạnh và ép tách (chi tiết tại mục 1.2.B). Hàn cắt tách rời từng túi chế phẩm, sinh mã chế phẩm con (`Component_ID` = `DIN + Product_Code`) gắn với `DIN` gốc. | **Đầu vào:** Túi máu toàn phần đạt chuẩn.<br>**Đầu ra:** Túi mẹ chuyển `SEPARATED_PARENT`; các túi con ở trạng thái `COMPONENT_QUARANTINED`. | Hoàn tất ly tâm & cấp đông đúng **khung thời gian vàng ($6 - 8$ giờ)** tính từ lúc rút kim đối với HTTDL và KTC. |
| **2.3. Xét nghiệm miễn dịch huyết học** | KTV Phòng Xét nghiệm Sàng lọc | Thực hiện từ ống mẫu người hiến:<br>- Định nhóm $\text{ABO}$ bằng 2 phương pháp (huyết thanh mẫu và hồng cầu mẫu).<br>- Định nhóm $\text{Rh(D)}$ (bắt buộc làm kỹ thuật xác định $\text{Rh(D)}$ yếu — Weak D/$\text{D}^u$ nếu phản ứng ban đầu âm tính).<br>- Sàng lọc kháng thể bất thường (KTBT) trong huyết thanh người hiến. | **Đầu vào:** Ống mẫu máu EDTA/Serum.<br>**Đầu ra:** Nhóm máu $\text{ABO}$, $\text{Rh(D)}$ khẳng định và kết quả KTBT. | Kết quả 2 phương pháp $\text{ABO}$ hòa hợp, khớp với kết quả định nhóm sơ bộ/lịch sử người hiến (nếu có). |
| **2.4. Xét nghiệm sàng lọc bệnh truyền nhiễm (TTI)** | KTV Phòng Xét nghiệm Sàng lọc | Bắt buộc sàng lọc **5 tác nhân** theo Thông tư 26/2013/TT-BYT bằng huyết thanh học (ELISA/CMIA/CLIA) và NAT (HIV, HBV, HCV):<br>- Viêm gan B ($\text{HBsAg}$, $\text{HBV-DNA}$).<br>- Viêm gan C ($\text{Anti-HCV}$, $\text{HCV-RNA}$).<br>- HIV ($\text{HIV Ag/Ab}$, $\text{HIV-RNA}$).<br>- Giang mai ($\text{Syphilis}$).<br>- Sốt rét ($\text{Malaria}$).<br>Lưu mẫu huyết thanh người hiến ở tủ âm sâu **tối thiểu 2 năm**. | **Đầu vào:** Ống mẫu xét nghiệm.<br>**Đầu ra:** Kết quả định tính/chỉ số S/CO của 5 tác nhân (tự động từ LIS hoặc nhập tay đối chiếu kép). | Nội kiểm (IQC) đạt chuẩn; đủ 100% kết quả 5 tác nhân + định nhóm $\text{ABO/Rh}$. |
| **2.5. Duyệt kết quả, Loại bỏ túi không đạt & Dán nhãn chính thức** | Trưởng khoa / KTV Trưởng | Đối chiếu chéo kết quả miễn dịch và TTI:<br>- **Nếu có bất kỳ chỉ số TTI nào dương tính hoặc nghi ngờ (Grayzone không âm tính sau lặp lại):** Kích hoạt **Cascade Block** khóa cứng toàn bộ chế phẩm cùng `DIN` sang `BLOCKED`, chuyển kho biệt trữ hủy và kích hoạt tư vấn người hiến.<br>- **Nếu 100% TTI âm tính & miễn dịch đạt:** Phê duyệt giải phóng lô máu, mở khóa in và dán **Nhãn chính thức ISBT 128** đè lên nhãn tạm, chuyển trạng thái sang `AVAILABLE`. | **Đầu vào:** Kết quả xét nghiệm đã duyệt, túi chế phẩm cách ly.<br>**Đầu ra:** Nhãn chính thức dán trên túi con, trạng thái `AVAILABLE` hoặc `BLOCKED`. | 100% TTI âm tính, có chữ ký duyệt điện tử của người có thẩm quyền (không trùng người nhập kết quả). |

#### B. Chi tiết kỹ thuật Điều chế Vật lý & Chuyển đổi Dữ liệu Logic (Bước 2.2)

Quá trình tách chiết từ máu toàn phần diễn ra trong **khung thời gian vàng ($6 - 8$ giờ kể từ lúc rút kim)** trong hệ thống kín vô trùng. Trước khi ly tâm tách tiểu cầu, túi máu toàn phần phải giữ ở $20^\circ\text{C} - 24^\circ\text{C}$.

* **Quy trình ly tâm 2 thì (PRP Method):**
  1. **Ly tâm nhẹ (Soft Spin, $\sim 2.000g$, 3–5 phút ở $22^\circ\text{C}$):** Tách lớp Khối hồng cầu (RBC) ở đáy và Huyết tương giàu tiểu cầu (PRP) ở trên.
  2. **Ép tách thì 1:** Đẩy PRP sang túi vệ tinh 1; đẩy dung dịch SAGM từ túi vệ tinh 2 vào túi hồng cầu gốc, hàn cắt tách rời **Túi con 1: Khối hồng cầu (RBC)**.
  3. **Ly tâm mạnh (Hard Spin, $\sim 4.000g$, 5–7 phút ở $22^\circ\text{C}$):** Ly tâm túi PRP ép tiểu cầu xuống đáy, phía trên là Huyết tương nghèo tiểu cầu (PPP).
  4. **Ép tách thì 2:** Chuyển huyết tương sang túi vệ tinh còn lại (giữ lại $50 - 70\text{ ml}$ hòa tan tiểu cầu). Hàn cắt tách rời **Túi con 2: Huyết tương tươi đông lạnh (FFP)** (cấp đông nhanh dưới $-25^\circ\text{C}$) và **Túi con 3: Khối tiểu cầu (PLT)** (đưa vào tủ lắc $20^\circ\text{C} - 24^\circ\text{C}$).

* **Thông số kỹ thuật chuẩn của 3 chế phẩm con (từ túi $450\text{ ml}$):**

| Thuộc tính nghiệp vụ | Túi con 1: Khối hồng cầu (RBC in SAGM) | Túi con 2: Huyết tương tươi đông lạnh (FFP) | Túi con 3: Khối tiểu cầu (PLT) |
| :--- | :--- | :--- | :--- |
| **Thể tích chuẩn** | $250 - 300\text{ ml}$ (Hematocrit $55\% - 65\%$) | $200 - 250\text{ ml}$ | $50 - 70\text{ ml}$ ($\ge 5,5 \times 10^{10}$ tiểu cầu) |
| **Nhiệt độ bảo quản** | $2^\circ\text{C} - 6^\circ\text{C}$ | Dưới $-25^\circ\text{C}$ | $20^\circ\text{C} - 24^\circ\text{C}$, lắc liên tục $60 - 70\text{ vòng/phút}$ |
| **Hạn sử dụng chuẩn** | 42 ngày (SAGM) / 35 ngày (CPDA-1) | 12 tháng kể từ ngày lấy máu | 3 ngày (túi thường) / 5 ngày (túi thoáng khí) |
| **Thời điểm tính hạn** | Tính từ ngày giờ lấy máu toàn phần | Tính từ ngày giờ lấy máu (cấp đông trong 6–8h) | Tính từ ngày giờ lấy máu toàn phần |

* **Chuyển đổi dữ liệu nguyên tử (Atomic Split Transaction):** Khi KTV xác nhận tách chiết, toàn bộ thao tác thực thi trong **1 Database Transaction duy nhất**: đóng túi mẹ sang `SEPARATED_PARENT` (thể tích khả dụng về $0$) và sinh đồng thời các bản ghi túi con ở trạng thái `COMPONENT_QUARANTINED` mang khóa `DIN + Product_Code`, thể tích thực tế, nhiệt độ bảo quản và hạn dùng riêng.

#### C. Luồng tiếp nhận Chế phẩm máu từ nguồn ngoài (External Blood Bag Intake)

Áp dụng khi bệnh viện nhập bổ sung chế phẩm máu đã qua sàng lọc và dán nhãn chính thức từ Viện/Trung tâm Huyết học – Truyền máu hoặc bệnh viện khác:

1. **Kiểm tra bàn giao & Dây chuyền lạnh:** KTV tiếp nhận kiểm tra biên bản/phiếu xuất từ cơ sở cung cấp (`Source_Facility`), đối chiếu nhiệt độ thùng vận chuyển, hạn dùng, ngoại quan túi và tính nguyên vẹn của nhãn ISBT 128 gốc.
2. **Định nhóm máu xác nhận (Confirmatory Re-typing):** Theo Thông tư 26/2013/TT-BYT, đối với KHC/Máu toàn phần nguồn ngoài, KTV bắt buộc định lại nhóm $\text{ABO}$ (và $\text{Rh(D)}$ nếu túi ghi $\text{Rh-}$) từ đoạn dây túi máu trước khi nhập kho khả dụng.
3. **Nhập kho hệ thống:** Ghi nhận đầy đủ `External_DIN`, `Product_Code`, `Source_Facility`, `BloodGroup`, `Expiry_DateTime`, `Received_Temperature` và phân vị trí lưu trữ (`StorageLocation`).
   * Nếu đạt toàn bộ điều kiện: Túi máu đi thẳng vào trạng thái **`AVAILABLE`** (bỏ qua Giai đoạn 1 và 2).
   * Nếu sai lệch nhiệt độ, vỡ/tan máu hoặc sai nhóm máu: Từ chối tiếp nhận hoặc chuyển thẳng sang **`BLOCKED` / `DAMAGED`** và lập biên bản gửi cơ sở cung cấp.

---

### 1.3. Giai đoạn 3: Lưu trữ, Dự trù & Cấp phát máu nội viện

#### A. Bảng luồng nghiệp vụ Lưu trữ & Xử lý Phiếu dự trù tại Kho máu

| Bước thực hiện | Bộ phận/Vai trò thực hiện | Hành động chi tiết | Dữ liệu đầu vào/đầu ra | Điều kiện chuyển bước |
| :--- | :--- | :--- | :--- | :--- |
| **3.1. Nhập kho & Lưu trữ phân vùng** | Thủ kho máu | Quét mã nhập kho túi `AVAILABLE` vào tủ bảo quản đúng dải nhiệt độ (KHC $2^\circ\text{C} - 6^\circ\text{C}$; HTTDL $< -25^\circ\text{C}$; KTC tủ lắc $20^\circ\text{C} - 24^\circ\text{C}$). Sắp xếp theo nhóm $\text{ABO/Rh}$ và nguyên tắc **FEFO** (Hết hạn trước xuất trước). | **Đầu vào:** Túi `AVAILABLE`.<br>**Đầu ra:** Tọa độ lưu trữ (`StorageLocation`), tồn kho thời gian thực. | Nhiệt độ tủ nằm trong chuẩn; loại tủ khớp với yêu cầu nhiệt độ của loại chế phẩm. |
| **3.2. Chỉ định truyền máu & Lập phiếu dự trù** | Bác sĩ điều trị (Khoa lâm sàng) | Kê y lệnh truyền máu: chọn loại chế phẩm, số lượng, mức độ khẩn cấp (**Thường quy / Khẩn cấp / Tối khẩn cấp**), chỉ định đặc biệt (máu tươi $< 5-7$ ngày, chiếu xạ, rửa hồng cầu) và thời gian dự kiến truyền. | **Đầu vào:** Hồ sơ bệnh án, cận lâm sàng.<br>**Đầu ra:** Phiếu dự trù máu (`Order_ID`). | Đủ thông tin hành chính, chẩn đoán, tiền sử truyền máu/thai sản và xác nhận của bác sĩ. |
| **3.3. Lấy mẫu máu bệnh nhân** | Điều dưỡng khoa lâm sàng | Đối chiếu trực tiếp định danh người bệnh tại giường. Lấy 2 ống máu (EDTA và không chống đông, $3 - 5\text{ ml}$), dán nhãn ngay tại giường (Họ tên, `PID`, Khoa/Giường, Ngày giờ lấy, Người lấy) và gửi về Kho máu kèm Phiếu dự trù. | **Đầu vào:** Phiếu dự trù, định danh bệnh nhân.<br>**Đầu ra:** 2 ống mẫu máu bệnh nhân dán nhãn chuẩn. | Nhãn dán ngay tại giường, khớp tuyệt đối với Phiếu dự trù. |
| **3.4. Tiếp nhận & Kiểm tra hợp lệ mẫu** | KTV Phòng Phát máu | Quét `Order_ID` và mã ống mẫu. Kiểm tra hành chính, chất lượng mẫu (không tan máu, không đông cục, không pha loãng). Kiểm tra hiệu lực mẫu lưu: nếu bệnh nhân có tiền sử truyền máu hoặc mang thai trong **3 tháng gần nhất**, mẫu chỉ có giá trị làm hòa hợp tối đa **72 giờ** kể từ lúc lấy. | **Đầu vào:** Ống mẫu, Phiếu dự trù.<br>**Đầu ra:** Xác nhận tiếp nhận mẫu hợp lệ (`Sample_ID`). | **Hard-stop:** Sai lệch nhãn, nhãn mờ nhòe, mẫu tan máu hoặc quá hạn 72 giờ đều bị từ chối bắt buộc lấy lại mẫu mới. |
| **3.5. Xét nghiệm tiền truyền máu & Đặt giữ túi (`RESERVED`)** | KTV Phòng Phát máu | - Định nhóm $\text{ABO}$ (2 phương pháp), $\text{Rh(D)}$ của bệnh nhân; đối chiếu lịch sử nhóm máu `PID`.<br>- Sàng lọc KTBT của bệnh nhân.<br>- Hệ thống gợi ý túi `AVAILABLE` theo **FEFO** và **Ma trận tương thích $\text{ABO/Rh}$**. KTV quét chọn túi khóa trạng thái **`RESERVED`** (ràng buộc $1-1$ với `Order_ID` & `Patient_ID`).<br>- *Cơ chế giải phóng đặt giữ:* Túi `RESERVED` quá **48–72 giờ** (cấu hình theo bệnh viện) không được xuất kho sẽ có cảnh báo và tự động/cho phép nhả về `AVAILABLE`. | **Đầu vào:** Mẫu bệnh nhân, kho `AVAILABLE`.<br>**Đầu ra:** Nhóm máu bệnh nhân khẳng định, trạng thái túi `RESERVED`. | Nhóm máu khớp lịch sử; nếu KTBT dương tính phải chọn túi âm tính kháng nguyên tương ứng. |
| **3.6. Phản ứng hòa hợp (Cross-match) & Chuẩn bị chế phẩm** | KTV Phòng Phát máu | Cắt đoạn dây túi máu (pilot segment) làm phản ứng hòa hợp trên **3 môi trường**: (1) Nước muối sinh lý $22^\circ\text{C}$, (2) $37^\circ\text{C}$ (LISS/Albumin), (3) **AHG / Coombs gián tiếp** hoặc Gelcard.<br>- *Chuẩn bị đặc biệt & Cập nhật hạn dùng tự động:*<br>  + **Rã đông HTTDL ($37^\circ\text{C}$):** hạn dùng mới tối đa **24 giờ** ở $2^\circ\text{C} - 6^\circ\text{C}$.<br>  + **Rã đông Tủa lạnh:** hạn dùng mới tối đa **6 giờ** ở $20^\circ\text{C} - 24^\circ\text{C}$.<br>  + **Chiếu xạ KHC ($25 - 50\text{ Gy}$):** hạn dùng mới tối đa **28 ngày** kể từ lúc chiếu xạ (hoặc giữ hạn gốc nếu ngắn hơn).<br>  + **Rửa KHC:** hạn dùng mới tối đa **24 giờ** ở $2^\circ\text{C} - 6^\circ\text{C}$.<br>- *Lưu mẫu sau cấp phát:* Lưu ống mẫu bệnh nhân và đoạn dây túi máu ở $2^\circ\text{C} - 6^\circ\text{C}$ **tối thiểu 7 ngày** sau truyền theo Thông tư 26. | **Đầu vào:** Đoạn dây túi `RESERVED`, huyết thanh bệnh nhân.<br>**Đầu ra:** Kết quả Cross-match (`COMPATIBLE` / `INCOMPATIBLE`), hạn dùng cập nhật sau xử lý đặc biệt. | Phản ứng hòa hợp âm tính cả 3 giai đoạn và chứng tự thân âm tính. (Nếu dương tính $\rightarrow$ trả túi về `AVAILABLE` và chọn túi khác). |
| **3.7. Đối chiếu kép, Xuất kho & Bàn giao dây chuyền lạnh** | 2 KTV Phát máu & Nhân viên Khoa Lâm sàng | In **Phiếu truyền máu**. **Hai KTV** cùng quét mã vạch và đọc đối chiếu chéo Túi máu – Phiếu dự trù – Phiếu truyền máu (**Double-Check**). Xác nhận xuất kho chuyển từ `RESERVED` sang **`ISSUED`**. Đóng gói thùng lạnh chuyên dụng, ghi rõ giờ xuất kho và ký biên bản giao nhận lâm sàng. | **Đầu vào:** Túi hòa hợp đạt, Phiếu truyền máu.<br>**Đầu ra:** Trạng thái `ISSUED`, Biên bản bàn giao (`Handover_Session`). | Hai KTV xác nhận khớp $100\%$, người nhận ký xác nhận và dùng thùng lạnh chuyên dụng. |

#### B. Ma trận tương thích $\text{ABO/Rh}$ & Phân biệt 3 mức độ khẩn cấp

**1. Ma trận tương thích $\text{ABO/Rh}$ khi cấp phát:**
Nguyên tắc chung là **ưu tiên hàng đầu cấp phát cùng nhóm $\text{ABO}$ và $\text{Rh(D)}$**. Khi kho thiếu máu cùng nhóm và được bác sĩ/KTV trưởng xác nhận, hệ thống cho phép cấp phát **khác nhóm nhưng hòa hợp miễn dịch** theo bảng sau:

| Nhóm máu Bệnh nhân | Khối hồng cầu (RBC) — Ưu tiên $\rightarrow$ Hòa hợp thay thế | Huyết tương (FFP) — Ưu tiên $\rightarrow$ Hòa hợp thay thế | Khối tiểu cầu (PLT) — Ưu tiên $\rightarrow$ Hòa hợp thay thế |
| :--- | :--- | :--- | :--- |
| **Nhóm O** | `O` (chỉ nhận `O`) | `O` $\rightarrow$ `A`, `B`, `AB` | `O` $\rightarrow$ `A`, `B`, `AB` *(khác nhóm ưu tiên ít huyết tương)* |
| **Nhóm A** | `A` $\rightarrow$ `O` | `A` $\rightarrow$ `AB` | `A` $\rightarrow$ `AB`, `O` *(hiệu giá thấp)*, `B` *(tình huống đặc biệt)* |
| **Nhóm B** | `B` $\rightarrow$ `O` | `B` $\rightarrow$ `AB` | `B` $\rightarrow$ `AB`, `O` *(hiệu giá thấp)*, `A` *(tình huống đặc biệt)* |
| **Nhóm AB** | `AB` $\rightarrow$ `A`, `B`, `O` | `AB` (chỉ nhận `AB`) | `AB` $\rightarrow$ `A`, `B`, `O` |
| **Hệ Rh(D)** | `Rh(-)` nhận `Rh(-)` *(chỉ nhận `Rh(+)` khi tối khẩn cấp đe dọa tính mạng ở nam hoặc nữ $> 50$ tuổi và có xác nhận bác sĩ)*; `Rh(+)` nhận `Rh(+)` hoặc `Rh(-)` | Không bắt buộc hòa hợp `Rh(D)` | Ưu tiên cùng `Rh(D)`; nếu truyền PLT `Rh(+)` cho nữ `< 50` tuổi `Rh(-)` cần cảnh báo xem xét dự phòng Anti-D |

**2. Ba luồng cấp phát theo mức độ khẩn cấp:**

| Tiêu chí nghiệp vụ | Mức độ 1: Thường quy (Routine) | Mức độ 2: Khẩn cấp (Urgent) | Mức độ 3: Tối khẩn cấp (Ultra-Urgent) |
| :--- | :--- | :--- | :--- |
| **Thời gian đáp ứng (TAT)** | $45 - 60$ phút | $15 - 30$ phút | Dưới $5 - 10$ phút |
| **Mẫu máu bệnh nhân trước xuất** | Bắt buộc có mẫu hợp lệ | Bắt buộc có mẫu hợp lệ | Xuất máu trước; bắt buộc lấy mẫu bệnh nhân **trước khi cắm kim truyền** |
| **Định nhóm $\text{ABO/Rh}$ bệnh nhân** | Hoàn tất đủ 2 phương pháp trước xuất | Hoàn tất định nhóm nhanh trước xuất | Chưa kịp làm (dùng nhóm phổ thông an toàn) |
| **Phản ứng hòa hợp (Cross-match)** | Hoàn tất đủ 3 môi trường ($22^\circ\text{C}$, $37^\circ\text{C}$, AHG) trước xuất | Xong giai đoạn 1 ($22^\circ\text{C}$) trước xuất; bắt buộc làm tiếp $37^\circ\text{C}$/AHG sau xuất | Chưa làm trước xuất; bắt buộc làm hồi cứu $100\%$ ngay khi có mẫu bệnh nhân |
| **Lựa chọn nhóm máu túi xuất** | Cùng nhóm (hoặc khác nhóm hòa hợp theo Ma trận) | Cùng nhóm (hoặc khác nhóm hòa hợp theo Ma trận) | KHC **`O Rh(-)`** (ưu tiên nữ $< 50$ tuổi/trẻ em; `O Rh(+)` cho nam/nữ $> 50$ tuổi nếu hết `O-`), HTTDL **`AB`**, KTC **`AB`** |
| **Cờ & Cảnh báo hệ thống** | Xuất kho tiêu chuẩn | Cờ `URGENT_PENDING_AHG`, nhãn cảnh báo vàng/cam | Cờ `EMERGENCY_BYPASS`, nhãn đỏ đậm *"CHƯA HÒA HỢP"*; báo động đỏ ngay nếu phát hiện bất đồng khi làm hồi cứu |

#### C. Quy tắc & Luồng hoàn trả túi máu từ Khoa Lâm sàng về Kho máu

Khi hoãn truyền và khoa lâm sàng hoàn trả túi máu đã xuất (`ISSUED`), hệ thống chuyển sang trạng thái trung gian **`RETURNED_TO_STOCK`** và cưỡng bức **Bảng kiểm dây chuyền lạnh**:

1. **Quy tắc 30 phút (30-Minute Rule):** Đối với KHC/Máu toàn phần, thời gian từ `Issued_Timestamp` đến `Return_Timestamp` phải **$\le 30$ phút** (trừ khi bảo quản liên tục trong thùng lạnh chuyên dụng của Khoa Huyết học có bằng chứng duy trì $2^\circ\text{C} - 6^\circ\text{C}$).
2. **Nhiệt độ kiểm tra:** Nhiệt độ bề mặt túi khi nhận lại phải **$\le 10^\circ\text{C}$**. Nếu $> 10^\circ\text{C}$, loại bỏ ngay (`DAMAGED`) bất kể thời gian rời kho.
3. **Tính toàn vẹn & Cảm quan:** Còn nguyên màng niêm phong cổng truyền, còn đủ đốt dây (segments), không cất trong tủ lạnh sinh hoạt/ngăn đá, không tan máu/cục máu đông/đổi màu bất thường.
4. **Quy tắc đặc thù theo chế phẩm:**
   * **KHC (RBC):** Đạt đủ điều kiện $\rightarrow$ tái nhập tủ $2^\circ\text{C} - 6^\circ\text{C}$, gỡ liên kết `Order_ID`/`Patient_ID`, chuyển về `AVAILABLE` với hạn dùng gốc.
   * **HTTDL (FFP) & Tủa lạnh:** Chưa rã đông (đông cứng hoàn toàn) và rời tủ âm sâu $\le 15 - 20$ phút trong thùng cách nhiệt khô $\rightarrow$ nhập lại tủ âm sâu. **Đã rã đông ở $37^\circ\text{C}$ tuyệt đối cấm cấp đông lại:** nếu hoàn trả $\le 30$ phút và $\le 10^\circ\text{C}$, nhập tủ $2^\circ\text{C} - 6^\circ\text{C}$ với hạn dùng mới tối đa **24 giờ từ lúc rã đông** (HTTDL) hoặc **6 giờ** ở $20^\circ\text{C} - 24^\circ\text{C}$ (Tủa lạnh).
   * **KTC (PLT):** Để yên không lắc quá $30 - 60$ phút hoặc đặt nhầm vào tủ lạnh $2^\circ\text{C} - 6^\circ\text{C}$ $\rightarrow$ bắt buộc chuyển **`DAMAGED`**.

---

### 1.4. Giai đoạn 4: Truyền máu lâm sàng & Theo dõi sau truyền

| Bước thực hiện | Bộ phận/Vai trò thực hiện | Hành động chi tiết | Dữ liệu đầu vào/đầu ra | Điều kiện chuyển bước |
| :--- | :--- | :--- | :--- | :--- |
| **4.1. Tiếp nhận máu tại khoa lâm sàng** | Điều dưỡng khoa lâm sàng | Kiểm tra ngoại quan, màu sắc, hạn dùng và thông tin Phiếu truyền máu. Chuẩn bị truyền trong vòng **30 phút** từ khi rời kho (cấm cất tủ lạnh sinh hoạt). | **Đầu vào:** Túi `ISSUED`, Phiếu truyền máu.<br>**Đầu ra:** Xác nhận tiếp nhận tại khoa. | Thời gian từ xuất kho đến chuẩn bị truyền $\le 30$ phút. |
| **4.2. Định nhóm tại giường & Đối chiếu 5 đúng** | Bác sĩ & Điều dưỡng tại giường | - Đối chiếu 5 đúng trực tiếp tại giường (hỏi bệnh nhân, vòng tay định danh, hồ sơ bệnh án, Phiếu truyền máu, nhãn túi).<br>- Thực hiện **định nhóm $\text{ABO}$ tại giường** (Bedside ABO grouping) từ máu bệnh nhân và dây túi máu (với KHC/MTP).<br>- Ghi nhận dấu hiệu sinh tồn (Mạch, Nhiệt độ, Huyết áp, Nhịp thở, $\text{SpO}_2$) trước truyền. | **Đầu vào:** Bệnh nhân, Túi máu, Thẻ định nhóm tại giường.<br>**Đầu ra:** Kết quả định nhóm tại giường, sinh hiệu trước truyền. | Định nhóm tại giường và thông tin hành chính khớp $100\%$. |
| **4.3. Thực hiện truyền máu & Theo dõi sát** | Điều dưỡng & Bác sĩ theo dõi | Dùng bộ dây truyền có bầu lọc ($170 - 200\text{ }\mu\text{m}$). Truyền chậm **$15 - 20\text{ giọt/phút}$ trong 15 phút đầu** và theo dõi trực tiếp tại giường. Sau 15 phút ổn định mới tăng tốc theo y lệnh (KHC truyền xong **$\le 4$ giờ**; KTC trong $15 - 30$ phút). Ghi nhận sinh hiệu mỗi 30 phút. | **Đầu vào:** Túi máu, bộ dây truyền có bầu lọc.<br>**Đầu ra:** Trạng thái `TRANSFUSING`, bảng theo dõi sinh hiệu. | Không xuất hiện phản ứng bất thường trong suốt quá trình truyền. |
| **4.4. Xử trí tai biến truyền máu (Nếu xảy ra)** | Bác sĩ / Điều dưỡng / Khoa Huyết học | Khi có dấu hiệu bất thường (rét run, sốt, mề đay, khó thở, đau lưng, tụt HA, tiểu đỏ):<br>- Ngừng truyền ngay, giữ đường truyền bằng $\text{NaCl } 0,9\%$ dây mới, cấp cứu theo phác đồ.<br>- Niêm phong túi máu truyền dở + dây truyền; lấy mẫu máu tay đối diện + nước tiểu đầu tiên gửi khẩn về Khoa Huyết học kèm Phiếu báo cáo tai biến để điều tra (Coombs trực tiếp, định lại nhóm, cấy khuẩn). | **Đầu vào:** Bệnh nhân có tai biến, túi truyền dở, bệnh phẩm sau truyền.<br>**Đầu ra:** Trạng thái `ADVERSE_REACTION_HOLD`, Phiếu báo cáo tai biến, kích hoạt khóa ngược túi anh em cùng `DIN`. | Ổn định bệnh nhân và bàn giao đủ bệnh phẩm điều tra về Khoa Huyết học. |
| **4.5. Kết thúc truyền máu & Lưu vỏ túi 24 giờ** | Điều dưỡng thực hiện | Khóa dây, tháo kim, ghi nhận sinh hiệu sau truyền, giờ kết thúc và thể tích thực truyền. Chuyển túi máu sang trạng thái kết thúc **`TRANSFUSED_COMPLETED`** (không chuyển sang `DISCARDED` để bảo toàn chính xác chỉ số tiêu hủy máu). Lưu vỏ túi rỗng tại khoa lâm sàng **24 giờ** để phòng phản ứng muộn; sau 24 giờ an toàn mới tiêu hủy vỏ túi rác thải y tế và cập nhật trường phụ `EmptyBagDisposedAt`. | **Đầu vào:** Vỏ túi rỗng, sinh hiệu sau truyền.<br>**Đầu ra:** Trạng thái kết thúc `TRANSFUSED_COMPLETED`, mốc `EmptyBagDisposedAt` sau 24 giờ. | Ghi chép đầy đủ bệnh án; hoàn tất theo dõi vỏ túi 24 giờ (mẫu bệnh nhân & dây túi lưu tại Kho máu đủ 7 ngày). |

---

## PHẦN 2: KIẾN TRÚC MÃ VẠCH ISBT 128 & TRUY XUẤT NGUỒN GỐC

### 2.1. Cấu trúc mã vạch ISBT 128 & Cơ chế dán nhãn 2 giai đoạn

Hệ thống định danh duy nhất từng túi chế phẩm bằng **Khóa kết hợp (`DIN` + `Product_Code`)**:

1. **Data Structure 001 — Mã lần hiến máu (`DIN`):** 13 ký tự dữ liệu + 2 ký tự cờ kiểm soát (VD: `=A999926004892` + `FF`). Túi mẹ, cả 3 túi con (`RBC`, `FFP`, `PLT`) và các ống mẫu xét nghiệm dùng **chung 1 chuỗi `DIN` 13 ký tự**.
2. **Data Structure 003 — Mã chế phẩm (`Product_Code`):** 8 ký tự (VD: `E0306V00` = KHC SAGM tình nguyện nguyên đơn vị; chia nhỏ túi nhi khoa đổi 2 ký tự cuối thành `A0`/`B0` hoặc `01`/`02`).
3. **Data Structure 002 — Nhóm máu $\text{ABO/Rh(D)}$:** Chỉ sinh ra sau khi định nhóm khẳng định hoàn tất (chưa có ở giai đoạn cách ly).
4. **Data Structure 004/005 — Hạn sử dụng:** Cấp riêng cho từng túi con và tự động cập nhật khi rã đông/chiếu xạ/rửa.

* **Cơ chế dán nhãn 2 giai đoạn:**
  * *Giai đoạn 1 (Nhãn tạm thời — Quarantine Label):* Dán khi lấy máu và tách chiết, chỉ có `DIN` + mã chế phẩm tạm (không có $\text{ABO/Rh}$, hệ thống khóa không cho xuất lâm sàng).
  * *Giai đoạn 2 (Nhãn chính thức — Final Release Label):* Chỉ mở khóa in khi 100% TTI âm tính + Trưởng khoa duyệt giải phóng lô máu, dán đè lên nhãn tạm.
  * *Trường hợp túi máu nguồn ngoài:* Giữ nguyên `External_DIN` + `Product_Code` của cơ sở cung cấp, gắn thêm `Source_Facility` và cờ xác nhận đã định lại nhóm máu tại viện.

### 2.2. Mô hình liên kết dữ liệu & Truy vết hai chiều (Traceability)

Chuỗi liên kết khóa ngoại khép kín:
`[Lô túi vật tư (Bag_Lot_Number)]` + `[Người hiến (Donor_ID) hoặc Nguồn ngoài (Source_Facility)]` $\leftrightarrow$ `[Túi toàn phần (DIN)]` $\leftrightarrow$ `[Các túi chế phẩm (Component_ID)]` $\leftrightarrow$ `[Phiếu dự trù / Cross-match / Bàn giao]` $\leftrightarrow$ `[Bệnh nhân (Patient_ID)]`

* **Chế phẩm trộn (Pooled Components):** Nếu triển khai Tiểu cầu Pool, tạo `Pool_Component_ID` mới kèm bảng trung gian `Component_Pool_Mapping` ($N:1$) ánh xạ về toàn bộ các `Component_ID` và `DIN` gốc.
* **Truy vết ngược (Backward Traceability):** Từ `Patient_ID` gặp tai biến $\rightarrow$ `Transfusion_Record` $\rightarrow$ `Component_ID` $\rightarrow$ `Crossmatch_Log` & tọa độ mẫu lưu 7 ngày + nhật ký nhiệt độ tủ $\rightarrow$ `DIN` gốc $\rightarrow$ tọa độ ống huyết thanh lưu 2 năm $\rightarrow$ `Donor_ID` (hoặc `Source_Facility`) và `Bag_Lot_Number`.
* **Truy vết xuôi (Forward Traceability):** Từ `Donor_ID` dương tính ở kỳ hiến sau (**Lookback**) hoặc `Bag_Lot_Number` bị thu hồi lỗi sản xuất $\rightarrow$ quét mọi `DIN` & `Component_ID`: túi còn tồn (`AVAILABLE`/`RESERVED`) lập tức khóa `BLOCKED` thu hồi; túi đã xuất/truyền (`ISSUED`/`TRANSFUSING`/`TRANSFUSED_COMPLETED`) xuất danh sách cảnh báo khẩn gồm `Patient_ID`, Khoa và Bác sĩ điều trị.

---

## PHẦN 3: VÒNG ĐỜI TÚI MÁU & MÁY TRẠNG THÁI (17 TRẠNG THÁI)

### 3.1. Ba quy tắc đồng bộ trạng thái Mẹ – Con

1. **Phân tách vòng đời khi tách chiết (Lifecycle Forking):** Hoàn tất tách chiết $\rightarrow$ túi mẹ khóa ở `SEPARATED_PARENT`, sinh đồng thời các túi con khởi đầu tại `COMPONENT_QUARANTINED`.
2. **Đồng bộ cưỡng bức từ kết quả xét nghiệm (Upstream Synchronous Cascade):** Kết quả TTI gắn với `DIN` tác động đồng thời ($1$-to-All) lên mọi túi con. Bất kỳ 1 TTI dương tính/nghi ngờ nào $\rightarrow$ **Cascade Block** chuyển đồng loạt tất cả túi con sang `BLOCKED` kèm cảnh báo tọa độ tủ.
3. **Vòng đời độc lập & Khóa ngược Cảnh giác truyền máu (Downstream Asynchronous & Reverse Lock):** Sau khi đạt `AVAILABLE`, các túi con vận hành độc lập. Nếu 1 túi con xảy ra tai biến nghi nhiễm khuẩn (`ADVERSE_REACTION_HOLD`), hệ thống tự động khóa ngược (`BLOCKED`) các túi anh em cùng `DIN` còn tồn kho cho đến khi có kết luận điều tra.

### 3.2. Danh mục 17 trạng thái chi tiết

*(Lưu ý: Túi rỗng chưa sử dụng được quản lý theo Lô/Số lượng tại kho vật tư; thực thể túi máu cá thể chỉ khởi tạo từ trạng thái #1 khi gán `DIN` lấy máu, hoặc vào thẳng trạng thái #8 đối với túi máu nguồn ngoài đạt kiểm định).*

1. **`ASSIGNED_FOR_COLLECTION` (Đã gán mã `DIN` / Chờ lấy máu):** Khởi tạo từ `Bag_Lot_Number` và ghép cặp với `Donor_ID`.
   * *Tiếp theo hợp lệ:* `COLLECTING`; `DAMAGED` (hỏng túi đã mở, vỡ ven hủy bộ túi).
2. **`COLLECTING` (Đang thu thập máu):** Máu toàn phần đang chảy vào túi.
   * *Tiếp theo hợp lệ:* `COLLECTED_QUARANTINED`; `DAMAGED` (thiếu thể tích, quá thời gian gây đông dây, vỡ túi).
3. **`COLLECTED_QUARANTINED` (Máu thô đã thu thập & Cách ly):** Túi máu toàn phần đã lấy xong, đang bảo quản tạm/vận chuyển/chờ điều chế.
   * *Tiếp theo hợp lệ:* `PROCESSING` (tách chiết); `COMPONENT_QUARANTINED` (giữ nguyên dạng máu toàn phần); `DAMAGED` (sai nhiệt độ vận chuyển, vỡ túi, mất ống mẫu).
4. **`PROCESSING` (Đang điều chế tách chiết):** Đang ly tâm lạnh và ép tách thành phần máu.
   * *Tiếp theo hợp lệ:* `SEPARATED_PARENT` (đồng thời sinh các túi con ở `COMPONENT_QUARANTINED`); `DAMAGED` (vỡ túi ly tâm, lỗi kỹ thuật).
5. **`SEPARATED_PARENT` (Túi mẹ đã tách chiết — Terminal State của túi mẹ):** Đóng vòng đời vật lý của túi toàn phần gốc, giữ vai trò liên kết `DIN`.
   * *Tiếp theo hợp lệ:* Không có.
6. **`COMPONENT_QUARANTINED` (Chế phẩm cách ly chờ sàng lọc):** Các túi con đang chờ đủ kết quả định nhóm $\text{ABO/Rh}$ và 5 TTI.
   * *Tiếp theo hợp lệ:* `AVAILABLE` (100% đạt & duyệt nhãn chính thức); `BLOCKED` (TTI dương tính/nghi ngờ); `DAMAGED` (rò rỉ/hỏng vật lý); `EXPIRED` (quá hạn trước khi kịp giải phóng, đặc biệt với PLT).
7. **`BLOCKED` (Bị khóa / Cách ly biệt trữ):** Khóa cứng do TTI dương tính/nghi ngờ, kháng thể bất thường mạnh, sự cố nhiệt độ tủ lạnh, Lookback hoặc khóa ngược tai biến.
   * *Tiếp theo hợp lệ:* `DISCARDED` (luồng chính); `EXPIRED` (quá hạn trong khi đang biệt trữ); `AVAILABLE` (**chỉ cho phép** nếu khóa tạm do sự cố tủ lạnh hoặc điều tra lô anh em có biên bản thẩm định đạt — **tuyệt đối cấm mở khóa nếu TTI dương tính**).
8. **`AVAILABLE` (Sẵn sàng cấp phát / Lưu kho):** Đã dán nhãn chính thức ISBT 128 (hoặc túi nguồn ngoài đã kiểm định + định lại nhóm máu đạt), sẵn sàng cấp phát.
   * *Tiếp theo hợp lệ:* `RESERVED`; `EXPIRED`; `DAMAGED`; `BLOCKED`.
9. **`RESERVED` (Đã đặt giữ / Đang làm hòa hợp):** Khóa $1-1$ với `Order_ID` và `Patient_ID`.
   * *Tiếp theo hợp lệ:* `ISSUED` (hòa hợp đạt & xuất kho); `AVAILABLE` (không hòa hợp, hủy phiếu dự trù hoặc quá thời hạn đặt giữ 48–72h); `EXPIRED`; `BLOCKED` (Lookback/sự cố tủ lạnh).
10. **`ISSUED` (Đã xuất kho cấp phát):** Đã rời kho máu, bàn giao cho khoa lâm sàng.
    * *Tiếp theo hợp lệ:* `TRANSFUSING`; `RETURNED_TO_STOCK`; `DAMAGED` (quá 30 phút không truyền hoặc rơi vỡ).
11. **`RETURNED_TO_STOCK` (Hoàn trả chờ thẩm định dây chuyền lạnh):** Trạng thái trung gian kiểm tra checklist hoàn trả.
    * *Tiếp theo hợp lệ:* `AVAILABLE` (đạt $\le 30$ phút, $\le 10^\circ\text{C}$, nguyên vẹn); `DAMAGED` (vi phạm dây chuyền lạnh).
12. **`TRANSFUSING` (Đang truyền cho bệnh nhân):** Đang truyền trực tiếp tại giường bệnh.
    * *Tiếp theo hợp lệ:* `TRANSFUSED_COMPLETED`; `ADVERSE_REACTION_HOLD`.
13. **`ADVERSE_REACTION_HOLD` (Tạm dừng do tai biến / Đang điều tra):** Ngừng truyền đột ngột, niêm phong túi và dây truyền gửi Khoa Huyết học điều tra.
    * *Tiếp theo hợp lệ:* `DISCARDED` (sau khi hoàn tất xét nghiệm điều tra).
14. **`TRANSFUSED_COMPLETED` (Đã truyền hoàn tất — Terminal State thành công):** Truyền hết chế phẩm an toàn. Vỏ túi rỗng lưu 24 giờ tại khoa lâm sàng và theo dõi hủy vỏ qua trường `EmptyBagDisposedAt` (KHÔNG chuyển sang `DISCARDED`).
    * *Tiếp theo hợp lệ:* Không có ở luồng bình thường; ngoại lệ duy nhất chuyển sang `ADVERSE_REACTION_HOLD` nếu xuất hiện phản ứng truyền máu muộn trong vòng 24 giờ cần thu hồi vỏ túi điều tra.
15. **`EXPIRED` (Hết hạn sử dụng):** Quá `Expiry_DateTime` do Background Job tự động quét (từ `AVAILABLE`, `COMPONENT_QUARANTINED`, `RESERVED`, `BLOCKED`).
    * *Tiếp theo hợp lệ:* `DISCARDED` (sau khi lập biên bản hủy máu hết hạn).
16. **`DAMAGED` (Hư hỏng vật lý / Không đạt chất lượng):** Rò rỉ, vỡ túi, tan máu, đông dây, sai nhiệt độ bảo quản.
    * *Tiếp theo hợp lệ:* `DISCARDED` (sau khi lập biên bản hủy bỏ).
17. **`DISCARDED` (Đã tiêu hủy máu không sử dụng — Terminal State tiêu hủy):** Chỉ dành cho các túi máu bị hủy bỏ do dương tính TTI, hết hạn, hư hỏng hoặc tai biến (phục vụ tính chính xác tỷ lệ hủy máu — Wastage Rate).
    * *Tiếp theo hợp lệ:* Không có.

### 3.3. Sơ đồ Luồng Trạng thái Toàn diện (Mermaid)

```mermaid
flowchart TD
    classDef parentNode fill:#e3f2fd,stroke:#1565c0,stroke-width:2px,color:#0d47a1
    classDef quarantineNode fill:#fff8e1,stroke:#f57f17,stroke-width:2px,color:#e65100
    classDef validNode fill:#e8f5f9,stroke:#00695c,stroke-width:2px,color:#004d40
    classDef successNode fill:#e8f5e9,stroke:#2e7d32,stroke-width:2px,color:#1b5e20
    classDef clinicalNode fill:#f3e5f5,stroke:#6a1b9a,stroke-width:2px,color:#4a148c
    classDef errorNode fill:#ffebee,stroke:#c62828,stroke-width:2px,color:#b71c1c
    classDef terminalNode fill:#eceff1,stroke:#37474f,stroke-width:2px,color:#263238

    subgraph PARENT_LIFECYCLE ["GIAI DOAN 1: TUI MAU TOAN PHAN (DIN GOC TU LO VAT TU)"]
        ASSIGNED["ASSIGNED_FOR_COLLECTION<br/>(Khoi tao tu Lo vat tu & gan DIN)"]:::parentNode
        COLLECTING["COLLECTING<br/>(Dang lay mau <= 12 phut)"]:::parentNode
        WB_QUAR["COLLECTED_QUARANTINED<br/>(Mau tho - Cach ly)"]:::quarantineNode
        PROCESSING["PROCESSING<br/>(Dang ly tam & ep tach)"]:::parentNode
        SEP_PARENT(["SEPARATED_PARENT<br/>(Tui me da tach - Dong vong doi)"]):::terminalNode

        ASSIGNED -->|"Bat dau choc kim"| COLLECTING
        COLLECTING -->|"Du the tich & han day"| WB_QUAR
        WB_QUAR -->|"Tach chiet (< 6-8h)"| PROCESSING
        PROCESSING -->|"Hoan tat tach chiet"| SEP_PARENT
    end

    subgraph CHILD_SEPARATION ["GIAI DOAN 2: TUI CON, SANG LOC & NGUON NGOAI"]
        SPLIT_EVENT{{"Atomic Split Transaction"}}:::quarantineNode
        COMP_Q["COMPONENT_QUARANTINED<br/>(RBC / FFP / PLT cho xet nghiem)"]:::quarantineNode
        LIS_GATE{"Duyet ket qua<br/>(5 TTI + ABO/Rh + Truong khoa)"}:::quarantineNode
        EXT_IN{{"Tiep nhan nguon ngoai<br/>(Kiem tra lanh + Dinh lai ABO)"}}:::validNode

        SEP_PARENT -.->|"Sinh dong thoi"| SPLIT_EVENT
        SPLIT_EVENT --> COMP_Q
        WB_QUAR -->|"Giu nguyen Mau toan phan"| COMP_Q
        COMP_Q --> LIS_GATE
    end

    subgraph CHILD_INDEPENDENT ["GIAI DOAN 3 & 4: LUU KHO, CAP PHAT & TRUYEN MAU"]
        AVAILABLE["AVAILABLE<br/>(San sang cap phat)"]:::successNode
        RESERVED["RESERVED<br/>(Dat giu 1-1 / Cross-match)"]:::clinicalNode
        ISSUED["ISSUED<br/>(Da xuat kho)"]:::clinicalNode
        RETURNED["RETURNED_TO_STOCK<br/>(Kiem dinh hoan tra)"]:::quarantineNode
        TRANSFUSING["TRANSFUSING<br/>(Dang truyen tai giuong)"]:::clinicalNode
        COMPLETED(["TRANSFUSED_COMPLETED<br/>(Truyen xong - Luu vo tui 24h)"]):::successNode

        LIS_GATE -->|"100% Am tinh & Nhan ISBT 128"| AVAILABLE
        EXT_IN -->|"Dat kiem dinh & Re-typing"| AVAILABLE
        AVAILABLE -->|"Chon tui (FEFO + Tuong thich)"| RESERVED
        RESERVED -->|"Khong hoa hop / Huy / Qua 48-72h"| AVAILABLE
        RESERVED -->|"Cross-match dat & Doi chieu kep"| ISSUED
        ISSUED -->|"Hoan truyen"| RETURNED
        RETURNED -->|"Dat <= 30p, <= 10 C"| AVAILABLE
        ISSUED -->|"Doi chieu 5 dung & Dinh nhom giuong"| TRANSFUSING
        TRANSFUSING -->|"Truyen het an toan"| COMPLETED
    end

    subgraph EXCEPTION_DISCARD ["NHANH BI KHOA, HU HONG, HET HAN & TIEU HUY"]
        BLOCKED["BLOCKED<br/>(Khoa cung / Biet tru)"]:::errorNode
        DAMAGED["DAMAGED<br/>(Hu hong / Sai nhiet do)"]:::errorNode
        EXPIRED["EXPIRED<br/>(Qua han su dung)"]:::errorNode
        ADVERSE["ADVERSE_REACTION_HOLD<br/>(Tai bien - Dieu tra)"]:::errorNode
        DISCARDED(["DISCARDED<br/>(Da tieu huy - Tinh Wastage)"]):::terminalNode

        LIS_GATE -->|"TTI Duong tinh / Nghi ngo (Cascade)"| BLOCKED
        AVAILABLE & RESERVED -->|"Su co tu lanh / Lookback / Khoa nguoc"| BLOCKED
        BLOCKED -->|"Mo khoa co bien ban (CAM neu TTI+)"| AVAILABLE
        EXT_IN -->|"Khong dat kiem dinh"| BLOCKED

        ASSIGNED & COLLECTING & WB_QUAR & PROCESSING -->|"Loi ky thuat / Vo tui / Sai nhiet"| DAMAGED
        COMP_Q & AVAILABLE & ISSUED -->|"Ro ri / Ro vo / Qua 30p"| DAMAGED
        RETURNED -->|"Vi pham > 30p hoac > 10 C"| DAMAGED

        COMP_Q & AVAILABLE & RESERVED & BLOCKED -->|"Batch Job qua han dung"| EXPIRED

        TRANSFUSING -->|"Phan ung cap tinh"| ADVERSE
        COMPLETED -->|"Phan ung muon trong 24h"| ADVERSE
        ADVERSE -.->|"Khoa nguoc tui anh em cung DIN"| BLOCKED

        BLOCKED & DAMAGED & EXPIRED & ADVERSE -->|"Lap & duyet bien ban huy"| DISCARDED
    end
```

### 3.4. Các ràng buộc kiểm soát trạng thái (State-Guard Rules)

1. **Chống hồi sinh túi hủy (`No-Resurrection Guard`):** Túi đã rơi vào `BLOCKED` (do TTI dương tính), `DAMAGED`, `EXPIRED` hoặc `DISCARDED` **tuyệt đối cấm** mọi API chuyển ngược về `AVAILABLE` (kể cả Admin).
2. **Ràng buộc $1-1$ & Chống Race Condition tại `RESERVED`:** Một `Component_ID` đang `RESERVED` bị khóa đồng thời (Optimistic/Pessimistic Lock) và ẩn khỏi danh sách khả dụng của mọi KTV khác.
3. **Lưu vết kiểm toán bất biến (Immutable Audit Log):** Mọi chuyển đổi trạng thái (`From_State` $\rightarrow$ `To_State`) bắt buộc ghi nhận `Timestamp`, `User_ID`, `Reason_Code` và thông số nhiệt độ (nếu liên quan) vào bảng nhật ký chỉ thêm mới (append-only).
4. **Tách bạch thống kê tiêu hủy & truyền hoàn tất:** Chỉ các túi kết thúc ở `DISCARDED` mới được tính vào báo cáo tỷ lệ hủy máu (Wastage Rate); túi truyền thành công dừng vĩnh viễn ở `TRANSFUSED_COMPLETED`.
5. **Đối chiếu kép (Dual-Verification) & Tách quyền phê duyệt:** Người duyệt giải phóng lô máu (Bước 2.5) không được trùng người nhập kết quả xét nghiệm; bước xuất kho (Bước 3.7) bắt buộc có xác nhận đối chiếu kép của 2 nhân viên.

---

## PHẦN 4: XỬ LÝ NGOẠI LỆ & RỦI RO NGHIỆP VỤ (EDGE CASES)

1. **TTI dương tính/nghi ngờ SAU KHI đã tách chiết:** Kích hoạt **Cascade Block** theo `DIN`, tự động khóa toàn bộ túi con sang `BLOCKED`, khóa in nhãn chính thức và hiển thị tọa độ tủ từng túi để thu hồi tiêu hủy.
2. **Hoàn trả túi máu đã xuất kho:** Cưỡng bức kiểm tra `RETURNED_TO_STOCK` ($\le 30$ phút, $\le 10^\circ\text{C}$, nguyên niêm phong; cấm cấp đông lại HTTDL đã rã đông và hạ hạn còn 24 giờ; hủy ngay PLT nếu để lạnh $2^\circ\text{C} - 6^\circ\text{C}$).
3. **Cấp phát tối khẩn cấp chưa hòa hợp (`EMERGENCY_BYPASS`):** Xuất KHC `O Rh(-)` / HTTDL `AB` kèm nhãn đỏ cảnh báo và cưỡng bức truy đuổi xét nghiệm hòa hợp hồi cứu; phát báo động đỏ ngay nếu phát hiện bất đồng.
4. **Sai lệch nhiệt độ tủ bảo quản (`Cold-Chain Excursion`):** Hỗ trợ **Phong tỏa hàng loạt theo `StorageLocation`** chuyển toàn bộ túi trong tủ sự cố sang `BLOCKED` (lý do `TEMP_EXCURSION`) chờ Hội đồng chuyên môn thẩm định mở khóa hoặc hủy.
5. **Truy vết ngược Lookback (người hiến dương tính ở kỳ hiến sau):** Quét toàn bộ lịch sử hiến trong tối thiểu 12 tháng của `Donor_ID`; tự động `BLOCKED` chế phẩm còn tồn kho và xuất danh sách bệnh nhân đã nhận máu để tầm soát.
6. **Tai biến truyền máu cấp/muộn (`ADVERSE_REACTION_HOLD`):** Kích hoạt **Khóa ngược Cảnh giác truyền máu** đối với các túi anh em cùng `DIN` còn tồn kho; hỗ trợ truy xuất nhanh mẫu lưu 7 ngày của bệnh nhân, mẫu lưu 2 năm của người hiến và hồ sơ Cross-match để điều tra nguyên nhân.