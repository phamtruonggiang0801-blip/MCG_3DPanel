using System.Collections.Generic;

namespace MCG_3DPanel.Services.Detail
{
    // ⚠️ File THUẦN C# — KHÔNG using Autodesk.*.

    /// <summary>Chọn panel chứa điểm khi khung bao các panel chồng nhau (7D-16C đè góc 7D-16P trên bản vẽ 9 panel).</summary>
    public static class PanelPickRules
    {
        /// <summary>Chỉ số panel cho <paramref name="p"/> trong các panel có khung bao chứa p: panel có Top Plate gần p nhất (p nằm trong
        /// tấm ⇒ 0), bằng nhau ⇒ khung bao nhỏ nhất. Không đọc được viền (null) ⇒ xếp sau panel đọc được. Rỗng ⇒ -1.</summary>
        public static int Choose(P2 p, IList<(IList<P2> Outline, double BoxArea)> candidates)
        {
            int best = -1;
            double bestD = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                double d = Distance(p, candidates[i].Outline);
                if (best >= 0 && (d > bestD || d == bestD && candidates[i].BoxArea >= candidates[best].BoxArea)) continue;
                best = i;
                bestD = d;
            }
            return best;
        }

        static double Distance(P2 p, IList<P2> outline)
        {
            if (outline == null || outline.Count < 3) return double.PositiveInfinity;
            bool inside = false;
            double best = double.PositiveInfinity;
            for (int i = 0, j = outline.Count - 1; i < outline.Count; j = i++)
            {
                P2 a = outline[i], b = outline[j];
                if ((a.Y > p.Y) != (b.Y > p.Y) && p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X) inside = !inside;
                double d = SectionCurveRules.DistanceToSegment(p, a, b);
                if (d < best) best = d;
            }
            return inside ? 0 : best;
        }
    }
}
