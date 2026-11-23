using System.Collections.Generic;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using MCG_3DPanel.Models;

namespace MCG_3DPanel.Services
{
    /// <summary>
    /// 1 bộ phận đã nhận diện: tham chiếu tới LWPolyline gốc + hình học WCS đã tính sẵn.
    /// Là "carrier" giữa ClassificationService (Phase 1) và Build3DService (Phase 2),
    /// nên mang kiểu hình học của AutoCAD (không phải POCO thuần).
    /// </summary>
    public class PanelPart
    {
        public ObjectId Id { get; set; }

        // Chuỗi ObjectId từ Block Reference NGOÀI CÙNG (trong Model Space) → … block lồng … → polyline lá.
        // Cần để highlight entity LỒNG trong block qua FullSubentityPath (Id trần không chọn được).
        public ObjectId[] IdPath { get; set; }

        /// <summary>Tên định nghĩa block từ block panel (phần tử 0) xuống tới block CHỨA TRỰC TIẾP part (phần tử cuối) — vai trò block ở
        /// tầng bất kỳ (spec 2026-11-20 block-roles). Part thuộc vai trò X ⇔ tên block X có trong chuỗi.</summary>
        public System.Collections.Generic.List<string> Owners { get; set; } = new System.Collections.Generic.List<string>();

        /// <summary>Part dựng từ Circle (lỗ tròn) — đếm lỗ lashing khi chọn vai trò.</summary>
        public bool IsCircle { get; set; }

        public PartType Type { get; set; }

        // Loại trước khi áp correction Kind (ClassificationService.ApplyTypeCorrections). null = part chưa qua bước đó.
        public PartType? AutoType { get; set; }

        // Các part cùng 1 Web logic (chuỗi collinear) chia sẻ GroupId. -1 = độc lập.
        public int GroupId { get; set; } = -1;

        // Hướng long-axis: true nếu nằm ngang (dx >= dy theo bbox WCS).
        // ⚠️ Chỉ có nghĩa với member SONG SONG TRỤC. Member CHÉO phải dùng <see cref="AxisDir"/>.
        public bool IsHorizontal { get; set; }

        // Trục dài THẬT (đơn vị, Z=0) lấy từ cạnh dài của polyline — đúng cả với member CHÉO.
        // Bbox KHÔNG suy ra được hướng khi member nằm chéo.
        public Vector3d AxisDir { get; set; }
        // Toạ độ tâm theo phương NGẮN (Y nếu ngang, X nếu đứng) — để test collinear.
        public double PerpCenter { get; set; }

        // Mã bracket (OB/OB1/IB/IB1/FB…) — chỉ set cho PartType.Bracket; null với loại khác.
        public string Code { get; set; }

        // Hướng BỤNG (bulb) — chỉ set cho PartType.HP (ClassificationService tính theo chiều đổ +
        // override "HP ngoài cùng đổ ra ngoài"). Zero nếu chưa xác định. Xem skill hp-profile.
        public Vector3d BellyDir { get; set; }

        public string Layer { get; set; }
        public int ColorIndex { get; set; }
        public int VertexCount { get; set; }

        public double Area { get; set; }              // diện tích footprint (mm²)
        public double FootprintThickness { get; set; } // cạnh NGẮN của rectangle (mm)
        public double MemberLength { get; set; }       // cạnh DÀI của rectangle (mm) — của RIÊNG part này (sau khi tách, nếu có)

        // Chỉ set cho PartType.FlatBar (FlatBarSplitter) — TỔNG chiều dài đường vẽ LIÊN TỤC gốc trong
        // Plan View (TRƯỚC khi tách tại chỗ giao HP) — xác nhận kỹ sư: người vẽ 2D kéo 1 polyline liên
        // tục xuyên qua HP, "chiều dài tổng" để so ngưỡng khoảng HP (Sniped End) là chiều dài đường vẽ
        // đó, KHÔNG PHẢI MemberLength của riêng từng đoạn sau khi tách. Xem skill sniped-end.
        public double FbTotalPlanLength { get; set; }

        // true = đoạn con do splitter cắt (GirderEndSplitter): builder phải dựng từ Vertices, KHÔNG clone
        // polyline gốc theo Id (1 Id ứng với nhiều đoạn).
        public bool FromVertices { get; set; }

        // ─── Tab Result / correction (2026-11-04) ─────────────────────────
        // Khoá ỔN ĐỊNH của part 2D giữa các lần phân loại cùng 1 bản 2D: "{handle}#{i}" (i = thứ tự trong nhóm
        // cùng Id). Gán sau WebBracketSplitter; đoạn con GirderEndSplitter copy từ part nguồn.
        public string SourceKey { get; set; }
        // Bracket: đảo hướng gấp lip (BracketBuilder.BendFoldSign nhân −1).
        public bool FlipFold { get; set; }
        // Web: loại member ở các đầu chạm HP/FB ("HP"/"FB") + có thể ép GE (có Web ⊥) / GB (có mốc toe).
        public List<string> EndTouchKinds { get; set; } = new List<string>();
        public bool GeAvailable { get; set; }
        public bool GbAvailable { get; set; }
        // HP/FB: đầu nào THỰC SỰ đã vát Sniped End (builder ghi, tab Result hiện) — lo/hi theo ResultCatalog.EndLabels.
        public bool SnipLo { get; set; }
        public bool SnipHi { get; set; }

        // GE tách từ 1 tấm Web liền: trỏ tới phần Web còn lại để Build3DService HỢP NHẤT lại thành 1 solid
        // (GE chỉ là cách gọi tên đầu girder, thực tế là 1 tấm liền mạch — kỹ sư xác nhận 2026-11-03).
        public PanelPart JoinWithWeb { get; set; }

        public Point3d Centroid { get; set; }          // tâm bbox (WCS)
        public Extents3d Bounds { get; set; }          // bbox (WCS)
        public Point3d[] Vertices { get; set; }         // đỉnh polyline (WCS) — cần cho FacePlate loe (chiếu mép thật)
        public Matrix3d Transform { get; set; }        // transform tích luỹ về WCS (dùng cho Build)
    }

    /// <summary>Kết quả phân loại 1 panel.</summary>
    public class ClassificationResult
    {
        public string PanelBlockName { get; set; }
        public List<PanelPart> Parts { get; } = new List<PanelPart>();
        public PanelPart TopPlate { get; set; }

        /// <summary>Vai trò block đã dùng (đọc MCG3D_ROLES hoặc tự chọn) — Build ghi lại lên block panel.</summary>
        public MCG_3DPanel.Services.Classify.RoleSet Roles { get; set; }

        /// <summary>Vai trò đã lưu không còn khớp ⇒ đã tự chọn lại (cũng nằm trong <see cref="Notes"/>); null nếu không.</summary>
        public string RolesNote { get; set; }

        /// <summary>Ghi chú chẩn đoán khi phân loại (part bị bỏ vì phi lý, nhận nhập nhằng…) — surface
        /// lên cả classify report lẫn build report để kỹ sư thấy.</summary>
        public List<string> Notes { get; } = new List<string>();

        /// <summary>Correction tab Result đã áp khi phân loại (theo SourceKey) — builder đọc phần không thuộc
        /// phân loại (Sniped End từng đầu, solid bị xoá).</summary>
        public IReadOnlyDictionary<string, Corrections.PartCorrection> Corrections { get; set; }
        /// <summary>DeleteKey các solid người dùng đã Delete (Build3DService xoá sau mọi boolean).</summary>
        public IReadOnlyCollection<string> DeletedKeys { get; set; }

        public IEnumerable<PanelPart> OfType(PartType t) => Parts.Where(p => p.Type == t);

        /// <summary>Các Web logic: gom part Web theo GroupId (mỗi nhóm = 1 web nhiều tầng dày).</summary>
        public IEnumerable<List<PanelPart>> WebRuns()
        {
            return OfType(PartType.Web).GroupBy(p => p.GroupId).Select(g => g.ToList());
        }

        /// <summary>
        /// Đếm "logic": Web = số run (nhóm collinear), các loại khác = số polyline.
        /// </summary>
        public Dictionary<PartType, int> Counts()
        {
            var d = Parts.Where(p => p.Type != PartType.Web)
                         .GroupBy(p => p.Type).ToDictionary(g => g.Key, g => g.Count());
            int webRuns = WebRuns().Count();
            if (webRuns > 0) d[PartType.Web] = webRuns;
            return d;
        }

        /// <summary>Chuỗi tóm tắt số lượng từng loại, để hiện trên status bar.</summary>
        public string Summary()
        {
            var order = new[] { PartType.TopPlate, PartType.Web, PartType.Flange, PartType.FacePlate, PartType.FlatBar, PartType.HP, PartType.Bracket, PartType.GirderEnd, PartType.CutOut, PartType.ClosedPlate, PartType.BackingPlate };
            var counts = Counts();
            var sb = new StringBuilder();
            foreach (var t in order)
            {
                counts.TryGetValue(t, out int n);
                if (sb.Length > 0) sb.Append("  ");
                sb.Append(t).Append(':').Append(n);
            }
            return sb.ToString();
        }
    }
}
