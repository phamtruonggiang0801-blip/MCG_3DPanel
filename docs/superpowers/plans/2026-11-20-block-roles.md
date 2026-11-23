# Vai trò block theo nội dung — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build 3D / Plan View / Detail / tab trên bản 2D không dựa vào tên block: vai trò Top Plate / Structure / Lashing Hole nhận
theo nội dung ở tầng bất kỳ, lưu trên block panel 2D, chọn lại được trên tab Input.

**Architecture:** Logic chọn vai trò thuần C# (`BlockRoles`) làm trên danh sách part đã thu (mỗi part biết chuỗi block chứa nó, tên
định nghĩa). Phân loại thay "block con cấp 1" bằng "block vai trò có trong chuỗi". Vai trò lưu XRecord `MCG3D_ROLES` trên định nghĩa
block panel (bản 2D + bản sao trong file 3D); Plan View / Detail tìm block vai trò + transform ghép bằng `RoleLocator`.

**Tech Stack:** C# / AutoCAD .NET, WPF, System.Text.Json, xUnit.

**Spec:** docs/superpowers/specs/2026-11-20-block-roles-design.md

## Global Constraints

- Build: `dotnet build -c Debug MCG_3DPanel.csproj -p:BuildStamp=$(date +%Y%m%d_%H%M%S)`; test: `cd tests/MCG_3DPanel.Tests && dotnet test`.
- File thuần (Services/Classify/BlockRoles.cs, Services/PlanView/*) KHÔNG `using Autodesk.*`; link file mới vào test project.
- Layer: Top Plate = `"0"` (`ClassifyUtil.LAYER_TOPPLATE`), kết cấu = `Mechanical-AM_0` (`ClassifyUtil.LAYER_WEB`).
- Top Plate = block chứa **trực tiếp** polyline layer 0 diện tích lớn nhất; Structure = block chứa trực tiếp tổng `MemberLength` AM_0 lớn
  nhất; Lashing Hole = block (≠ Top Plate, ≠ Structure) chứa trực tiếp nhiều vòng tròn nhất, không có ⇒ null. COG: theo tên "COG".
- Part thuộc vai trò X ⇔ tên block X có trong `PanelPart.Owners` (chuỗi tên định nghĩa block từ dưới block panel tới block chứa trực tiếp).
- XRecord `MCG3D_ROLES` trên định nghĩa block panel; JSON `{ "Version":1, "TopPlate":name, "Structure":name, "LashingHole":name|null }`.
- Vai trò lưu không còn khớp block nào trong panel ⇒ tự chọn lại + note `"The saved block roles no longer match (… renamed?) — chosen again by content."`.
- Bản vẽ đúng quy ước cũ (Top Plate / Structure là block con cấp 1) ⇒ kết quả phân loại y hệt hiện nay.
- Tên panel = tên block panel bỏ đuôi `_Assy` nếu có (`PanelNames.Panel`).
- Panel trên bản 2D = reference Model Space có `MCG3D_ROLES` hoặc `MCG3D_PENDING`, hoặc tên kết thúc `_Assy`.
- UI tiếng Anh; dropdown đổi vai trò KHÔNG tự Build; đánh dấu "chờ Build".

## Review Focus

1. Bản vẽ có block trung gian (Assy → X → {Top Plate, Structure}) — web / bracket trong biên boong KHÔNG thành CutOut.
2. Bản vẽ cũ đúng quy ước — số part theo loại không đổi so với trước (so 7D-16P / 7D-17P trên AutoCAD).
3. Tên block con trùng nhau ở 2 tầng (2 định nghĩa khác nhau không thể trùng tên trong 1 bản vẽ — nhưng 1 định nghĩa chèn 2 lần) —
   membership theo tên vẫn đúng.
4. Block vai trò bị đổi tên sau khi lưu — tự chọn lại, có note, không lỗi.
5. Block panel không có `_Assy` — tab 2D, Update, Plan View, Detail đều nhận panel; tên panel = tên block.

---

### Task 1: BlockRoles thuần C# — chọn, ứng viên, thuộc vai trò, JSON

**Files:**
- Create: `Services/Classify/BlockRoles.cs`, `Services/Classify/PanelNames.cs`
- Modify: `tests/MCG_3DPanel.Tests/MCG_3DPanel.Tests.csproj` (link 2 file)
- Test: `tests/MCG_3DPanel.Tests/BlockRolesTests.cs`

**Interfaces — Produces:**
- `sealed class RolePart { string Owner; string Layer; double Area; double Length; bool Circle; }` (Owner = tên block chứa trực tiếp).
- `sealed class RoleSet { string TopPlate; string Structure; string LashingHole; }` + `static string ToJson(RoleSet)`, `static RoleSet FromJson(string)` (hỏng ⇒ null).
- `static RoleSet BlockRoles.AutoPick(IEnumerable<RolePart> parts)` — luật ở Global Constraints.
- `static RoleSet BlockRoles.Resolve(RoleSet saved, IEnumerable<RolePart> parts, out string note)` — saved hợp lệ (TopPlate + Structure là
  Owner có thật; LashingHole null hoặc có thật) ⇒ dùng; ngược lại AutoPick + note.
- `enum Role { TopPlate, Structure, LashingHole }`; `sealed class RoleCandidate { string Block; double Score; string Summary; }`;
  `static List<RoleCandidate> BlockRoles.Candidates(Role role, IEnumerable<RolePart> parts)` — chỉ block có nội dung đúng vai trò,
  Score giảm dần. Summary: TopPlate `"plate {w} × {h} m, {n} holes"` (w/h = bbox tấm lớn nhất, m, 1 chữ số; holes = part layer 0 khác
  trong block), Structure `"{n} members, {L} m"`, LashingHole `"{n} holes"`.
- `static bool BlockRoles.In(IReadOnlyList<string> owners, string role)` (OrdinalIgnoreCase; role null ⇒ false).
- `static string PanelNames.Panel(string blockName)` — bỏ `_Assy` cuối nếu có.
  (RolePart cần thêm `MinX, MinY, MaxX, MaxY` cho Summary.)

- [ ] **Step 1: Test fail** — `BlockRolesTests`:
  - `AutoPick_FlatLayout`: parts {Owner "P_Top Plate", Layer "0", Area 2e8}, {Owner "P_Structure", AM_0, Length 5000}×3, {Owner "P_Lashing Hole", Circle}×4 ⇒ TopPlate "P_Top Plate", Structure "P_Structure", LashingHole "P_Lashing Hole".
  - `AutoPick_Nested_SameAsFlat`: cùng dữ liệu, Owner là tên block lồng bất kỳ ("TP", "ST") ⇒ chọn "TP" / "ST".
  - `AutoPick_NoCircles_LashingNull`.
  - `Resolve_SavedValid_Used` / `Resolve_SavedRenamed_AutoAndNote` (note chứa "no longer match").
  - `Candidates_TopPlate_OnlyLayer0Blocks_Ranked` — block chỉ có AM_0 không có trong danh sách; Summary `"plate 16.3 × 13.4 m, 6 holes"`.
  - `In_CaseInsensitive`, `In_NullRole_False`.
  - `Json_RoundTrip`, `Json_Broken_Null`.
  - `PanelNames`: `"7D-16P_Assy"` ⇒ `"7D-16P"`; `"CAS-0062242"` ⇒ `"CAS-0062242"`.
- [ ] **Step 2:** `dotnet test --filter BlockRolesTests` — Expected: FAIL (biên dịch).
- [ ] **Step 3:** Cài.
- [ ] **Step 4:** Cả bộ test — Expected: PASS.
- [ ] **Step 5: Commit** `feat(roles): pick block roles by content at any depth`

### Task 2: Phân loại theo block vai trò (sửa lỗi block trung gian)

**Files:**
- Modify: `Services/PanelPart.cs` (`List<string> Owners` trên PanelPart; `RoleSet Roles`, `string RolesNote` trên ClassificationResult)
- Modify: `Services/Classify/PartCollector.cs` (truyền chuỗi tên định nghĩa khi đệ quy — bỏ block panel ngoài cùng; COG vẫn bỏ qua)
- Modify: `Services/ClassificationService.cs`

**Interfaces:** Consumes Task 1 `RolePart`, `BlockRoles.Resolve/In`. Produces `ClassificationService.Classify(ObjectId srcRef, PanelPosition, corrections)` — đọc `MCG3D_ROLES` của định nghĩa `srcRef`, `Resolve`, ghi `result.Roles` / `result.RolesNote` (note cũng vào `result.Notes`).

- [ ] **Step 1:** `FilterToPanelBlocks`: giữ part có `In(Owners, Roles.TopPlate) || In(Owners, Roles.Structure)`.
- [ ] **Step 2:** Mọi chỗ `OwnerBlock(p) == topKey` (CutOut layer 0, fbCrossers, CutOut AM_0) ⇒ `BlockRoles.In(p.Owners, Roles.TopPlate)`; xoá `OwnerBlock`.
- [ ] **Step 3:** Build + cả bộ test — Expected: Build succeeded, PASS.
- [ ] **Step 4: Commit** `fix(classify): roles at any depth — structure inside a wrapper block is no longer cut as holes`

### Task 3: Lưu vai trò + nhận panel không cần `_Assy`

**Files:**
- Modify: `Services/Corrections/CorrectionXRecord.cs` (`RolesKey = "MCG3D_ROLES"`)
- Modify: `Commands/PanelCommands.cs` (`BuildOne`: ghi `RoleSet.ToJson(cls.Roles)` lên định nghĩa block 2D trong database dựng (file 3D) VÀ lên định nghĩa block nguồn trong bản 2D đang mở — khoá document; lỗi ghi bản 2D ⇒ `run.Problems`)
- Modify: `Commands/Remote3DSession.cs` (`AssyRefs`: thêm điều kiện có `MCG3D_ROLES`/`MCG3D_PENDING`), `Commands/Detail/DetailCommands.cs` (2 chỗ lọc `_Assy` + `Substring` ⇒ `PanelNames.Panel`), `Commands/Detail/Detail3DSource.cs`, `Commands/Detail/DetailComposer.cs`, `Commands/PlanViewSnapshot.cs` (tên panel ⇒ `PanelNames.Panel`)
- Create: `Commands/PanelBlocks.cs` — `static bool IsPanel(Transaction tr, BlockReference br)` dùng chung cho mọi chỗ lọc.

- [ ] **Step 1:** Cài theo danh sách. **Step 2:** Build + test PASS. **Step 3: Commit** `feat(roles): store roles on the 2D panel block; recognise panels without _Assy`

### Task 4: Plan View + Detail theo vai trò

**Files:**
- Create: `Commands/RoleLocator.cs` — `static (ObjectId Btr, Matrix3d ToPanel)? Find(Transaction tr, ObjectId panelBtr, string blockName)` (DFS định nghĩa, ghép `BlockTransform`, lần chèn đầu tiên) + `static RoleSet Read(Transaction tr, ObjectId panelBtr)` (XRecord; không có ⇒ quy ước tên cũ `<panel>_Top Plate`… nếu tồn tại).
- Modify: `Services/PlanView/PlanViewInput.cs` (`TopPlateBlockName`, `LashingHoleBlockName`), `Services/PlanView/SheetItemRules.cs` (chèn theo 2 tên đó), `Services/PlanView/HandDrawnRules.cs` (`IsReplaceable(..., IReadOnlyCollection<string> ownBlocks)` thay `panel + "_Top Plate"`…), `Commands/PlanViewSnapshot.cs` (`ReadDrafts` theo RoleLocator: Top Plate / Structure / Lashing Hole + COG tìm trong Top Plate rồi cả panel; `TopPlateBlockAt` / `LashingBlockOffset` từ `ToPanel`), `Commands/PlanViewWriter.cs` (truyền `ownBlocks`), `Commands/Detail/DetailComposer.cs` (skip + structure theo RoleSet).
- Test: `tests/MCG_3DPanel.Tests/PlanViewBuilderTests.cs`, `HandDrawnRulesTests.cs`

- [ ] **Step 1: Test fail:**
  - `LashingPlan_UsesRoleBlockNames` — `TopPlateBlockName = "TP"`, `LashingHoleBlockName = "LH"` ⇒ Inserts có Block "TP" và "LH", không có "7D-17P_Top Plate".
  - `HandDrawn_RoleBlockIsOwn` — BlockRef tên "TP" với `ownBlocks = {"TP"}` ⇒ không phải vẽ tay.
- [ ] **Step 2:** Chạy lọc — Expected: FAIL. **Step 3:** Cài (tên mặc định của 2 thuộc tính = `<panel>_Top Plate` / `<panel>_Lashing Hole` để test cũ giữ nguyên).
- [ ] **Step 4:** Build + cả bộ test PASS. **Step 5: Commit** `feat(roles): Plan View and Detail find role blocks by stored roles, not names`

### Task 5: Tab Input — 3 dropdown vai trò, Pick, sáng block, chờ Build

**Files:**
- Create: `Commands/RoleScanner.cs` — `static List<RolePart> Scan(Transaction tr, BlockReference panelRef)` (dùng PartCollector, lấy Owner + kích thước) và `static List<ObjectId[]> PathsOf(Transaction tr, BlockReference panelRef, string blockName)` (đường dẫn highlight các entity của block đó).
- Modify: `UI/PanelInputView.xaml(.cs)` — nhóm "Block roles" (3 ComboBox + nút Pick mỗi dòng), chỉ hiện khi drawing active là bản 2D có panel (`PanelBlocks.IsPanel`); item = `RoleCandidate` (hiện `Block — Summary`), mục đầu = vai trò đang lưu / tự chọn; Lashing Hole có "None".
  - Chọn dòng / rê chuột ⇒ `EntityHighlighter.ShowMany(PathsOf(...))`.
  - Pick ⇒ `CadPick` 1 đối tượng ⇒ block chứa trực tiếp ⇒ chọn nếu nằm trong ứng viên của vai trò, không thì báo `"That object is not in a block that can be the {role}."`.
  - Đổi ⇒ ghi `MCG3D_ROLES` lên định nghĩa block panel bản 2D (khoá document), dòng đánh dấu "(waiting for Build)", status `"Block roles changed — press Build 3D to rebuild with them."`.
- Modify: `UI/PaletteManager.cs` — nạp nhóm vai trò khi đổi drawing / sau Build (cùng chỗ `_input.ShowPanel`).

- [ ] **Step 1:** Cài. **Step 2:** Build + test PASS. **Step 3: Commit** `feat(roles): choose block roles on the Input tab`
- [ ] **Step 4: Thử AutoCAD (kỹ sư):**
  1. Bản vẽ cũ 7D-16P: Build ⇒ số solid / loại như trước; dropdown hiện `7D-16P_Top Plate` / `_Structure` / `_Lashing Hole`.
  2. Bản vẽ có block trung gian + tên lạ: Build ⇒ web / bracket dựng đúng (không thành lỗ); Plan View có mặt bằng lỗ lashing + COG; Detail không chép nét 2D đè hình cắt.
  3. Đổi Structure sang block khác bằng Pick ⇒ "waiting for Build" ⇒ Build (Save and Build ⇒ Update) ⇒ 3D theo block mới.
  4. Block panel không có `_Assy`: tab Result / Naming trên bản 2D có dòng, Update ▾, Plan View, Detail chạy.
