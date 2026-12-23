using System;
using System.Collections.Generic;
using System.Linq;

namespace MCG_3DPanel.Services.PlanView
{
    // ⚠️ File THUẦN C# — KHÔNG using Autodesk.* (link sang tests/MCG_3DPanel.Tests).

    /// <summary>Kích thước theo tờ mẫu 7D-17P (so sánh 2026-11-10):
    /// • mặt bằng chính CHỈ có 2 kích thước bao (dài dưới, rộng trái, chữ ±4 TOP PLATE);
    /// • nháp Lashing Hole chỉ ghi trên mặt bằng lỗ lashing: GIỮ điểm đo của nháp, đường kích thước ra chuỗi trái / trên tấm;
    ///   nháp có 1 đầu nằm trên đường bao tấm ⇒ AM_5, còn lại AM_4; + Ø lỗ lashing;
    /// • nháp Structure ghi trên mặt cắt — xem <see cref="SectionRules"/>.</summary>
    public static class DraftDimRules
    {
        public const string LayerLashing = "Mechanical-AM_5";   // chuẩn công ty = tờ 7D-17C (17P dùng AM_4)
        public const string LayerStructure = "Mechanical-AM_5";
        public const string OverallText = "<>{}{\\H0.71x;\\C3;%%p4}{{}}TOP PLATE";
        public const string LashingText = "<>-LASHING HOLES";

        /// <summary>Kích thước bao trên mặt bằng chính (hệ block), phía theo cạnh thẳng chính (<see cref="PlateGeometry.Edges"/>).
        /// Đường bao rỗng ⇒ góc khung bao.</summary>
        public static List<PvDim> Overall(PlanViewInput input, int scale)
        {
            var tp = input.TopPlate;
            var o = Outline(input);
            var e = PlateGeometry.MainEdges(o, tp);
            bool top = e.LengthOnTop, right = e.WidthOnRight;
            var (l1, l2) = PlateGeometry.OverallLength(o, top);
            var (w1, w2) = PlateGeometry.OverallWidth(o, right, SectionRules.MainEdges(input));
            return new List<PvDim>
            {
                new PvDim
                {
                    Space = PvSpace.Block, X1 = l1.Item1, Y1 = l1.Item2, X2 = l2.Item1, Y2 = l2.Item2,
                    LineX = l2.Item1, LineY = top ? tp.MaxY + PlanViewLayout.OverallGapH * scale : tp.MinY - PlanViewLayout.OverallGapH * scale,
                    Rotation = 0, Layer = LayerStructure, TextOverride = OverallText, Tmove = false,
                },
                new PvDim
                {
                    Space = PvSpace.Block, X1 = w1.Item1, Y1 = w1.Item2, X2 = w2.Item1, Y2 = w2.Item2,
                    LineX = right ? tp.MaxX + PlanViewLayout.OverallGapV * scale : tp.MinX - PlanViewLayout.OverallGapV * scale, LineY = w2.Item2,
                    Rotation = Math.PI / 2, Layer = LayerStructure, TextOverride = OverallText, Tmove = false,
                },
            };
        }
        /// <summary>Kích thước mặt bằng lỗ lashing (hệ block, dời <paramref name="shift"/> = độ lệch giữa lần chèn thứ 2 và _Assy).</summary>
        public static List<PvDim> Lashing(PlanViewInput input, int scale, (double dx, double dy) shift)
        {
            var tp = input.TopPlate;
            var o = Outline(input);
            var r = new List<PvDim>();
            var lash = input.Drafts.Where(x => x.Source == "LashingHole").ToList();
            var edges = PlateGeometry.MainEdges(o, tp);
            bool right = edges.WidthOnRight;   // chuỗi dọc phía cạnh thẳng (tờ 17C: phải; 17P: trái)
            double lineTop = tp.MaxY + PlanViewLayout.LashChainTop * scale,
                   lineLeft = right ? tp.MaxX + PlanViewLayout.LashChainSide * scale : tp.MinX - PlanViewLayout.LashChainSide * scale;
            double cx = (tp.MinX + tp.MaxX) / 2, cy = (tp.MinY + tp.MaxY) / 2;
            // Cột / hàng lỗ (để đặt kích thước cục bộ giữa 2 cột/hàng): từ tâm lỗ, không có thì từ đầu mút nháp.
            var holes = input.Lashing?.Holes.Count > 0 ? input.Lashing.Holes.ToList()
                      : lash.SelectMany(d => new[] { (X: d.X1, Y: d.Y1), (X: d.X2, Y: d.Y2) }).ToList();
            var cols = Distinct(holes.Select(h => h.X)); var rows = Distinct(holes.Select(h => h.Y));
            PvDim Add(double x1, double y1, double x2, double y2, double lx, double ly, bool horiz, string layer, string text, bool tmove, bool oblique = false)
            {
                var dim = new PvDim
                {
                    Space = PvSpace.Block, X1 = x1 + shift.dx, Y1 = y1 + shift.dy, X2 = x2 + shift.dx, Y2 = y2 + shift.dy,
                    LineX = lx + shift.dx, LineY = ly + shift.dy, Rotation = horiz ? 0 : Math.PI / 2,
                    Layer = layer, TextOverride = text, Tmove = tmove, Oblique = oblique,
                };
                r.Add(dim);
                return dim;
            }

            var chainH = new List<PvDraft>(); var chainV = new List<PvDraft>();
            var dimOf = new Dictionary<PvDraft, PvDim>();
            // Điểm đặt chuỗi như tờ tay 7D-17P: ngang (chuỗi trên) ⇒ lỗ TRÊN CÙNG của cột lỗ; dọc (chuỗi trái) ⇒ lỗ NGOÀI CÙNG TRÁI của
            // hàng lỗ; điểm không có lỗ (mép tấm) ⇒ ra mép tấm ngay hàng/cột đó (cắt đường bao lùi 1 mm vào trong).
            (double X, double Y) Snap(double x, double y, bool horiz)
            {
                var hs = input.Lashing?.Holes;
                if (hs == null || hs.Count == 0) return (x, y);   // không biết vị trí lỗ ⇒ giữ điểm của nháp
                if (horiz)
                {
                    var col = hs?.Where(p => Math.Abs(p.X - x) < Touch).ToList();
                    if (col != null && col.Count > 0) return (x, col.Max(p => p.Y));
                    return (x, PlateGeometry.Cut(o, 'Y', x + (x < cx ? Touch : -Touch), tp).Hi);
                }
                var row = hs?.Where(p => Math.Abs(p.Y - y) < Touch).ToList();
                if (row != null && row.Count > 0) return (right ? row.Max(p => p.X) : row.Min(p => p.X), y);
                // mép trái: mép thật ở hàng đó hoặc mép trái CHÍNH (đường cắt giữa panel), lấy cái ra ngoài hơn — tờ 7D-17P đo tới
                // x 0 ở góc trên (bỏ qua vết khuyết 264.85) và tới tai x −359 ở góc dưới.
                var rowCut = PlateGeometry.Cut(o, 'X', y + (y < cy ? Touch : -Touch), tp); var mainCut = PlateGeometry.Cut(o, 'X', cy, tp);
                return (right ? Math.Max(rowCut.Hi, mainCut.Hi) : Math.Min(rowCut.Lo, mainCut.Lo), y);
            }
            foreach (var d in lash)
            {
                bool horiz = Math.Abs(Math.Sin(d.Rotation)) < 0.01, vert = Math.Abs(Math.Cos(d.Rotation)) < 0.01;
                if (!horiz && !vert) continue;
                // Nháp "cục bộ": chồng lên 1 nháp DÀI hơn cùng trục (tờ 7D-17P: 480, 395.5, 470) ⇒ trong tấm, đường kích thước GIỮA
                // hàng/cột lỗ của nó và hàng/cột lỗ kế tiếp phía trong tấm; AM_5, "<>".
                var iv = Interval(d, horiz);
                bool local = lash.Any(e => e != d && SameAxis(e, horiz) && Overlap(iv, Interval(e, horiz)) > Touch && Len(e) > Len(d) + Touch);
                if (local)
                {
                    double at = horiz ? d.Y1 : d.X1, inward = horiz ? Math.Sign(cy - at) : Math.Sign(cx - at);
                    var next = (horiz ? rows : cols).Where(v => (v - at) * inward > Touch).OrderBy(v => Math.Abs(v - at)).ToList();
                    double mid = next.Count > 0 ? (at + next[0]) / 2 : (horiz ? d.LineY : d.LineX);
                    Add(d.X1, d.Y1, d.X2, d.Y2, horiz ? d.X2 : mid, horiz ? mid : d.Y2, horiz, LayerStructure, string.IsNullOrEmpty(d.Text) ? null : d.Text, d.Tmove);   // giữ chữ nháp (tờ 17C)
                    continue;
                }
                bool edge = PlateGeometry.OnOutline(o, d.X1, d.Y1) || PlateGeometry.OnOutline(o, d.X2, d.Y2);
                (horiz ? chainH : chainV).Add(d);
                var a = Snap(d.X1, d.Y1, horiz); var b = Snap(d.X2, d.Y2, horiz);
                dimOf[d] = Add(a.X, a.Y, b.X, b.Y, horiz ? d.X2 : lineLeft, horiz ? lineTop : d.Y2, horiz,
                    edge ? LayerStructure : LayerLashing, string.IsNullOrEmpty(d.Text) ? null : d.Text, d.Tmove, d.Oblique);
            }

            // Đầu chuỗi chưa tới CẠNH CHÍNH của tấm ⇒ kích thước THAM KHẢO "(<>)" từ lỗ ngoài cùng tới cạnh, xét cả 2 đầu
            // (tờ 7D-17C: 694.9 đầu trái chuỗi ngang, 172.9 đầu dưới chuỗi dọc — tới cạnh chính 181.9, bỏ vấu 176.4).
            void Close(List<PvDraft> chain, bool horiz)
            {
                if (chain.Count == 0) return;
                double row = horiz ? chain[0].Y1 : chain[0].X1;
                var ends = chain.SelectMany(d => horiz ? new[] { d.X1, d.X2 } : new[] { d.Y1, d.Y2 }).ToList();
                double lo = ends.Min(), hi = ends.Max();
                double edgeLo = horiz ? edges.Left.At : edges.Bottom.At, edgeHi = horiz ? edges.Right.At : edges.Top.At;
                double lineX = horiz ? 0 : lineLeft, lineY = horiz ? lineTop : 0;
                // onEdge: điểm cuối lấy trên mép thật ngay tại cạnh đó (cạnh không phải cạnh chính ⇒ góc tấm phía đặt chuỗi không tới được nó).
                void Ref(double from, double to, bool onEdge = false)
                {
                    var a = Snap(horiz ? from : row, horiz ? row : from, horiz); var b = Snap(horiz ? to : row, horiz ? row : to, horiz);
                    if (onEdge)
                    {
                        var cut = PlateGeometry.Cut(o, horiz ? 'Y' : 'X', to + (to < from ? Touch : -Touch), tp);
                        b = horiz ? (to, cut.Hi) : (right ? cut.Hi : cut.Lo, to);
                    }
                    Add(a.X, a.Y, b.X, b.Y, horiz ? to : lineX, horiz ? lineY : to, horiz, LayerStructure, "(<>)", false);
                }
                // Hở ≤ 1 mm giấy (nháp dừng sát cạnh — tờ 17C: 172.3 + 5.6 ⇒ "(<>)" 172.9): kéo đoạn cuối tới cạnh, ghi "(<>)".
                void End(double at, double edge, bool low)
                {
                    if (Math.Abs(at - edge) <= Touch) return;
                    // Lỗ ngoài cùng nằm NGOÀI cạnh chính (16C: lỗ 14089.9, cạnh dài nhất 10522.6 ⇒ "(3567.3)" đo ngược vào trong tấm):
                    // đo ra mép thật gần nhất phía ngoài lỗ (14237.4 ⇒ 147.5).
                    if (low ? at < edge : at > edge)
                    {
                        double real = PlateGeometry.EdgeOutside(o, tp, horiz ? 'X' : 'Y', low, at, longest: false);
                        if (Math.Abs(at - real) > Touch && (low ? real < at : real > at)) Ref(at, real, onEdge: true);
                        return;
                    }
                    if (Math.Abs(at - edge) > scale) { Ref(at, edge); return; }
                    double sh = horiz ? shift.dx : shift.dy;
                    var last = chain.Select(d => dimOf[d]).FirstOrDefault(x => Math.Abs((horiz ? x.X1 : x.Y1) - (at + sh)) < Touch || Math.Abs((horiz ? x.X2 : x.Y2) - (at + sh)) < Touch);
                    if (last == null) { Ref(at, edge); return; }
                    var p = Snap(horiz ? edge : row, horiz ? row : edge, horiz);
                    if (Math.Abs((horiz ? last.X1 : last.Y1) - (at + sh)) < Touch) { last.X1 = p.X + shift.dx; last.Y1 = p.Y + shift.dy; }
                    else { last.X2 = p.X + shift.dx; last.Y2 = p.Y + shift.dy; }
                    last.TextOverride = "(<>)"; last.Tmove = false;
                }
                End(lo, edgeLo, true);
                End(hi, edgeHi, false);
            }
            Close(chainH, true);
            Close(chainV, false);

            // COG: đo từ góc tham chiếu (mép phải tấm, y 0 của block) tới vòng tròn COG — dọc bên phải (ngoài chuỗi dọc nếu chuỗi ở
            // bên phải — tờ 17C 28.5), ngang ở chuỗi ngoài phía trên.
            if (input.Cog is (double gx, double gy, double gr))
            {
                Add(tp.MaxX, 0, gx + gr, gy, tp.MaxX + (right ? PlanViewLayout.LashCogSide : PlanViewLayout.LashCogSideNear) * scale, gy, false, LayerStructure, "<>", false);
                Add(tp.MaxX, 0, gx, gy + gr, gx, tp.MaxY + PlanViewLayout.LashCogTop * scale, true, LayerStructure, "<>", false);
            }

            if (input.Lashing != null)
            {
                var h = input.Lashing; double rad = h.Diameter / 2;
                // Lỗ ghi Ø: gần (tâm + 2.6% bề rộng, đáy + 16.7% chiều cao) — tờ 7D-17P ghi ở lỗ giữa-dưới; chữ xiên 28°.
                double hx = h.X, hy = h.Y;
                if (h.Holes.Count > 0)
                {
                    double px = cx + PlanViewLayout.DiaPickX * (tp.MaxX - tp.MinX), py = tp.MinY + PlanViewLayout.DiaPickY * (tp.MaxY - tp.MinY);
                    var best = h.Holes.OrderBy(p => (p.X - px) * (p.X - px) + (p.Y - py) * (p.Y - py)).First();
                    hx = best.X; hy = best.Y;
                }
                double a = PlanViewLayout.DiaAngleDeg * Math.PI / 180, ux = Math.Cos(a) * rad, uy = Math.Sin(a) * rad;
                r.Add(new PvDim
                {
                    Space = PvSpace.Block, Kind = "Diametric",
                    X1 = hx + ux + shift.dx, Y1 = hy + uy + shift.dy, X2 = hx - ux + shift.dx, Y2 = hy - uy + shift.dy,
                    Layer = LayerStructure, DimStyle = "AM_ISO$3", TextOverride = LashingText, Tmove = false,
                });
            }
            return r;
        }

        private const double Touch = 1.0;
        private static List<double> Distinct(IEnumerable<double> v)
        {
            var r = new List<double>();
            foreach (var x in v.OrderBy(x => x)) if (r.Count == 0 || x - r[r.Count - 1] > Touch) r.Add(x);
            return r;
        }
        private static (double Lo, double Hi) Interval(PvDraft d, bool horiz)
            => horiz ? (Math.Min(d.X1, d.X2), Math.Max(d.X1, d.X2)) : (Math.Min(d.Y1, d.Y2), Math.Max(d.Y1, d.Y2));
        private static bool SameAxis(PvDraft e, bool horiz)
            => horiz ? Math.Abs(Math.Sin(e.Rotation)) < 0.01 : Math.Abs(Math.Cos(e.Rotation)) < 0.01;
        private static double Overlap((double Lo, double Hi) a, (double Lo, double Hi) b) => Math.Min(a.Hi, b.Hi) - Math.Max(a.Lo, b.Lo);
        private static double Len(PvDraft d) => Math.Sqrt((d.X2 - d.X1) * (d.X2 - d.X1) + (d.Y2 - d.Y1) * (d.Y2 - d.Y1));

        internal static IReadOnlyList<(double X, double Y)> Outline(PlanViewInput input)
        {
            if (input.PlateOutline.Count >= 3) return input.PlateOutline;
            var tp = input.TopPlate;
            return new List<(double X, double Y)> { (tp.MinX, tp.MinY), (tp.MaxX, tp.MinY), (tp.MaxX, tp.MaxY), (tp.MinX, tp.MaxY) };
        }
    }
}
