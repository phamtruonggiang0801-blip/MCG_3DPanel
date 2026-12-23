# CONTEXT — MCG_3DPanel

Tool AutoCAD 2023 (.NET 4.8, WPF): nhận 1 Block Panel (Plan View 2D) → nhận diện các
bộ phận → extrude lên 3D theo thông số người dùng → gom thành 1 Block 3D.

Quy tắc nhận diện / thông số / định vị: xem skill **`.claude/skills/panel-parts-reference`**
(nguồn chân lý, luôn đọc trước khi sửa logic phân loại/dựng 3D).

## Kiến trúc thư mục

| Thư mục | Nội dung |
|---|---|
| `Commands/` | `PanelCommands.cs` — IExtensionApplication, điều phối Build; `MainCommand.cs` — lệnh duy nhất `MCG_3DPanel` |
| `UI/` | `PaletteManager.cs` (Singleton PaletteSet), `PanelInputView` / `PanelResultView` (2 tab WPF), `PanelStyles.xaml` (style đồng bộ Fitting) |
| `Services/` | `IInspectorService`/`InspectorService` (duyệt đệ quy block → JSON). Sắp có `ClassificationService`, `Build3DService` |
| `Models/` | POCO (sắp có: `PartType`, `PanelPart`, `PanelInput`) |
| `Utilities/` | `Json.cs` — `JsonWriter` + `JsonObject` (serializer tối giản, không NuGet) |
| gốc | `MCG_3DPanel.csproj`, `PackageContents.xml`, `deploy.bat` |

## Môi trường

- AutoCAD 2023 tại `C:\Program Files\Autodesk\AutoCAD 2023\` (ref `AcMgd`, `AcDbMgd`, `AcCoreMgd`, Private=false).
- Deploy: `deploy.bat` → build → copy bundle vào `%APPDATA%\Autodesk\ApplicationPlugins\MCG_3DPanel.bundle`.
- Lệnh duy nhất: `MCG_3DPanel` (mở palette). Nút palette chạy qua chính lệnh này (`MainCommand.Send`); KHÔNG thêm `[CommandMethod]` khác.

## Kế hoạch Phase

- **Phase 0 — Scaffold + Inspector** ✅ *(đã xong, chờ test trong AutoCAD)*: khung project, palette,
  nút Inspect duyệt đệ quy (kể cả nesting) → JSON. Mục đích: lấy dữ liệu thật để **xác nhận
  bảng nhận diện** trước khi dựng 3D.
- **Phase 1 — Nhận diện**: `Models` + `ClassificationService` áp bảng Layer/Color (skill reference).
- **Phase 2 — Dựng 3D + Preview**: `Build3DService` (Region→Extrude→Move) + preview.
- **Phase 3 — Assemble & Replace**: gom Block 3D, thay block 2D, layer `Mechanical-AM_0` ByLayer.
- **Phase 4 — Hoàn thiện**: xử lý lỗi, edge cases.

Backlog (park): HP bulb profile, Bracket (OB/IB/FB + mã dày), web nhiều chiều cao,
FB nhiều quy cách — chi tiết trong skill `panel-parts-reference`.

Girder End (skill `girder-end`) và Sniped End FlatBar (skill `sniped-end`) đã cài đặt (2026-08-26) —
chưa test trực quan trong AutoCAD, xem TODO trong từng skill.

Cutout on Web cho HP (skill `web-hp-cutout`, chi tiết **CO B**) đã cài đặt (2026-08-28): chỗ HP xuyên
ngang qua Web → `WebHpCutoutBuilder` trừ boolean lỗ hình tiết diện HP khỏi solid Web — chưa test trực quan.
