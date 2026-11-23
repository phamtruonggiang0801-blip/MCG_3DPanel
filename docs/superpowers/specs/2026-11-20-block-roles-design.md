# Vai trò block theo nội dung, chọn lại được — thiết kế

Ngày: 2026-11-20 · Trạng thái: chờ kỹ sư duyệt

## Mục đích và lý do

Người dùng thật không luôn đặt tên theo quy ước của tool:
- Block panel không có đuôi `_Assy`.
- Block con không tên `<panel>_Top Plate` / `_Structure` / `_Lashing Hole` (riêng block **COG** luôn đúng tên).
- Block Top Plate và block Structure có thể cùng nằm trong **một block trung gian**, block đó là con của block panel. **Không** có
  trường hợp boong và kết cấu vẽ chung trong 1 block (kỹ sư 2026-11-20).

Mục tiêu: Build 3D, Plan View, Detail và các tab trên bản 2D chạy đúng mà không dựa vào tên block. Tool tự nhận vai trò từng block
theo nội dung; nhận sai thì người dùng chọn lại trên tab Input và Build lại.

## Hiện trạng (đã đọc code)

- **Build** (`ClassificationService`): nhận theo nội dung nhưng gom part theo **block con cấp 1** (`OwnerBlock = IdPath[1]`):
  - `FilterToPanelBlocks`: giữ block cấp 1 chứa polyline layer 0 lớn nhất (Top Plate) + block cấp 1 có tổng chiều dài AM_0 lớn nhất.
  - Luật CutOut: part **cùng block cấp 1 với biên Top Plate** và **nằm hẳn trong biên** ⇒ lỗ khoét (cả layer 0 lẫn AM_0); FB tách tại
    member cắt ngang trừ các lỗ đó.
  - ⇒ Có block trung gian: Top Plate và Structure cùng block cấp 1 ⇒ mọi web / bracket / tấm nằm trong biên boong thành **lỗ khoét**
    — 3D sai, không cảnh báo. **Đây là lỗi phải sửa đầu tiên.**
- **Tên file 3D** = tên block panel + `_3D.dwg` (`Panel3DPath.Target`) — không cần `_Assy`.
- **Phụ thuộc đuôi `_Assy`**: `Remote3DSession.AssyRefs` (tab trên bản 2D), `DetailCommands` (tìm panel, `HasPanelWith3DFile`, tên
  panel), `Detail3DSource` / `DetailComposer` / `PlanViewSnapshot` (tên panel = cắt `_Assy`).
- **Phụ thuộc tên block con**:
  - `PlanViewSnapshot.ReadDrafts`: `_Top Plate` (điểm chèn, COG đọc TRONG block này), `_Structure` + `_Lashing Hole` (nháp AM_9,
    lỗ lashing, `HasLashingHoleBlock`). Sai tên ⇒ mất mặt bằng lỗ lashing, COG, kích thước nháp — không cảnh báo.
  - `SheetItemRules.LashingPlan` chèn lại block theo tên `<panel>_Top Plate` / `<panel>_Lashing Hole`; `TopPlateBlockAt` = điểm chèn
    block Top Plate **trực tiếp** trong `_Assy` (chưa tính block trung gian).
  - `HandDrawnRules`: `<panel>_Top Plate` / `_Lashing Hole` là block của tool (không phải vẽ tay).
  - `DetailComposer`: bỏ `<panel>_Top Plate` / `_Lashing Hole`, `_Structure` chỉ chép block ký hiệu ⇒ sai tên = chép nét 2D đè hình cắt.
- Tên panel hiển thị (nhãn, tên block mặt cắt `<panel>_X-X_MCG`, tiêu đề) = tên block panel bỏ `_Assy`.

## Mục tiêu

1. **Vai trò ở tầng bất kỳ.** Mỗi vai trò là 1 định nghĩa block nằm ở tầng bất kỳ trong block panel:
   - **Top Plate** — bắt buộc: block chứa trực tiếp polyline layer 0 diện tích lớn nhất (biên boong).
   - **Structure** — bắt buộc: block chứa trực tiếp tổng chiều dài nét AM_0 lớn nhất.
   - **Lashing Hole** — tuỳ chọn: block chứa trực tiếp vòng tròn lỗ lashing (không có ⇒ không có mặt bằng lỗ lashing, như hiện nay).
   - **COG**: vẫn nhận theo tên block "COG" (kỹ sư xác nhận luôn đúng tên), tìm ở mọi tầng.
   Part thuộc vai trò X khi block của X có mặt trong đường dẫn lồng của part (`IdPath`). Luật CutOut / lọc part / tách FB dùng
   **block vai trò** thay cho block cấp 1.
2. **Tự chọn khi Build**, theo luật nội dung trên; bản vẽ đúng quy ước cũ cho kết quả như hiện nay.
3. **Chọn lại trên tab Input** sau Build: 3 dropdown (Top Plate / Structure / Lashing Hole) — chỉ hiện khi đang ở bản 2D có panel.
   - Danh sách **lọc theo nội dung**: Top Plate = block có polyline layer 0 kín; Structure = block có nét AM_0; Lashing Hole = block có
     vòng tròn (+ mục "None"). Xếp theo độ phù hợp, block tool chọn đứng đầu. Mỗi dòng: tên block + tóm tắt nội dung (vd
     `7D-17P_Top Plate — plate 16.3 × 13.4 m, 6 holes`).
   - Nút **Pick** cạnh mỗi dropdown: bấm 1 nét trên bản vẽ ⇒ tool lấy block chứa trực tiếp nét đó làm vai trò.
   - Rê chuột / chọn 1 dòng ⇒ block đó sáng trên bản vẽ.
   - Đổi vai trò ⇒ ghi ngay lên block panel (bản 2D có thay đổi chưa lưu), dropdown đó đánh dấu **chờ Build**; nút Build nhắc. Bấm
     Build ⇒ "Save and Build" ⇒ panel có file 3D ⇒ chọn Update ⇒ dựng lại ngầm theo vai trò mới, giữ chỉnh sửa trên part còn khớp,
     báo số chỉnh sửa bị bỏ (luồng Update hiện có).
4. **Lưu vai trò trên block panel trong bản 2D** (phương án A — kỹ sư chọn): XRecord `MCG3D_ROLES` trên định nghĩa block panel.
   Build ghi lựa chọn (tự chọn hoặc người dùng chọn); lần Build / Update sau dùng lại. Bản 3D nhận bản sao (PanelMeta) để Plan View /
   Detail từ file 3D dùng được.
5. **Nhận panel trên bản 2D không cần `_Assy`**: block reference trong Model Space có `MCG3D_ROLES` (hoặc `MCG3D_PENDING`) là panel;
   bản vẽ cũ chưa có ⇒ vẫn nhận theo đuôi `_Assy` như hiện nay.
6. **Plan View / Detail theo vai trò, không theo tên**:
   - `ReadDrafts`, COG, lashing, `LashingBlockOffset`, `TopPlateBlockAt`: lấy từ block vai trò; điểm chèn là **transform ghép** từ
     block vai trò lên hệ block panel (kể cả qua block trung gian).
   - Mặt bằng lỗ lashing chèn lại **đúng định nghĩa block vai trò** (tên thật của nó) tại transform ghép.
   - `HandDrawnRules` / `DetailComposer`: so với tên thật của block vai trò thay cho `<panel>_...`.
7. **Tên panel** (nhãn, tên block mặt cắt, tên file Detail): tên block panel, bỏ đuôi `_Assy` nếu có.

## Không làm

- Boong và kết cấu vẽ chung 1 block (kỹ sư: không xảy ra).
- Đổi tên file 3D đã có (vẫn = tên block panel + `_3D`).
- Đổi vai trò từ file 3D (dropdown chỉ ở bản 2D — vai trò là thuộc tính của bản vẽ 2D).
- Nhận COG theo nội dung.

## Anti-goals

- Bản vẽ đúng quy ước cũ cho kết quả khác hiện nay.
- Tool chọn vai trò âm thầm sai mà người dùng không thấy để sửa (Input phải hiện tool đã chọn block nào).
- Danh sách dropdown dài không dùng được (phải lọc + tóm tắt + Pick).

## Phương án đã cân nhắc

- **A. Lưu vai trò trên block panel ở bản 2D** — CHỌN. Plan View / Detail / tab đọc thẳng bản 2D; Build ghi vào bản 2D (thêm 1 lần
  lưu, đã gộp "Save and Build").
- B. Chỉ lưu trong file 3D, bản 2D dò ngược mọi file `_3D*` — chậm khi nhiều file, mất vai trò nếu file 3D bị xoá / đổi tên.

## Quyết định của Claude (kỹ sư kiểm khi đọc)

- Vai trò lưu theo **tên định nghĩa block** (kèm handle để nhận nhanh); DC lại block cùng tên giữ được vai trò, block bị đổi tên ⇒ tự
  chọn lại và báo.
- Block COG tìm ở mọi tầng trong block Top Plate trước, không có thì cả panel.
- Dropdown đổi vai trò KHÔNG tự Build (người dùng bấm Build — đúng mô tả của kỹ sư); đánh dấu "chờ Build".
- Lashing Hole có mục "None".
- Tóm tắt nội dung tiếng Anh (UI tiếng Anh).

## Để người dựng tự quyết

- Điểm số xếp hạng ứng viên ngoài tiêu chí chính (diện tích / chiều dài / số vòng tròn).
- Định dạng JSON `MCG3D_ROLES`.
- Bố cục 3 dropdown trên tab Input theo `PanelStyles.xaml`.
