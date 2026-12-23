using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MCG_3DPanel.Services.Detail
{
    // ⚠️ File THUẦN C# — KHÔNG using Autodesk.* (link sang tests/MCG_3DPanel.Tests).

    /// <summary>1 ghi chú tấm có đường dẫn: mũi tên (Head) → gãy (Elbow) → đoạn ngang đỡ chữ (End). Toạ độ cục bộ block.</summary>
    public sealed class AnnNote
    {
        public string Key = "", Text = "";
        public P2 Head, Elbow, End;
        public bool Left;             // chữ chạy sang trái
    }

    /// <summary>Ghi chú tấm tự động (kỹ sư duyệt 2026-12-22): mỗi loại tấm 1 lần mỗi hình, chữ lấy từ 3D.</summary>
    public static class DetailNoteRules
    {
        public const double TextHeight = 30;
        const double CharW = 0.8 * TextHeight, LinePitch = 1.7 * TextHeight, Gap = 60, Reach = 80, Spacing = 30;
        /// <summary>Dải ký hiệu mặt cắt quanh Plan / View (mũi tên + chữ "4C", tới ~320 mm ngoài hình): ghi chú đứng ngoài dải này.</summary>
        const double MarkZone = 360;

        /// <summary>Section chỉ ghi bracket (bản tay ghi FB ở 5 / 45 section có FB); Plan / View ghi cả FB, Face Plate, Closing Plate.
        /// <paramref name="dims"/> đã đặt chỗ ⇒ chữ đứng ngoài các đường kích thước dọc.</summary>
        public static List<AnnNote> For(AnnInput i, IList<AnnDim> dims)
        {
            var pts = i.Parts.SelectMany(p => p.Cuts.SelectMany(c => c).Concat(p.Edges.SelectMany(e => e))).Concat(i.Top.SelectMany(l => l)).ToList();
            var res = new List<AnnNote>();
            double k = 1 / i.Scale;
            if (pts.Count == 0) return res;
            foreach (var g in i.Parts.Select(p => (p, text: Text(p, i.Section))).Where(x => x.text != null).GroupBy(x => x.text, StringComparer.Ordinal))
            {
                var best = g.Select(x => (cut: x.p.Cuts.Count > 0, edge: Longest(x.p))).Where(s => s.edge != null)
                    .OrderByDescending(s => s.cut).ThenByDescending(s => (s.edge[1] - s.edge[0]).Length).FirstOrDefault().edge;
                if (best != null) res.Add(new AnnNote { Key = "N|" + g.Key.Replace('\n', ' '), Text = g.Key, Head = (best[0] + best[1]) * 0.5 });
            }

            double x0 = pts.Min(p => p.X), x1 = pts.Max(p => p.X), mid = (x0 + x1) / 2;
            var v = (dims ?? new List<AnnDim>()).Where(d => d.Vertical).ToList();
            double left = v.Select(d => d.LineAt).Where(x => x < x0).DefaultIfEmpty(x0).Min() - Gap * k;
            double right = v.Select(d => d.LineAt).Where(x => x > x1).DefaultIfEmpty(x1).Max() + Gap * k;
            if (!i.Section)
            {
                left = Math.Min(left, x0 - MarkZone * k);
                right = Math.Max(right, x1 + MarkZone * k);
            }
            foreach (var n in res) n.Left = n.Head.X < mid;
            foreach (var side in res.GroupBy(n => n.Left))
            {
                // Từ trên xuống theo độ cao mũi tên ⇒ đường dẫn không cắt nhau; đè nhau ⇒ đẩy xuống
                double floor = double.MaxValue;
                foreach (var n in side.OrderByDescending(n => n.Head.Y).ThenBy(n => n.Text, StringComparer.Ordinal))
                {
                    int lines = n.Text.Split('\n').Length;
                    double h = lines * LinePitch * k;
                    double y = Math.Min(n.Head.Y + Reach * k / 2, floor - h - Spacing * k);
                    floor = y;
                    double run = n.Text.Split('\n').Max(t => t.Length) * CharW * k;
                    double x = side.Key ? left : right;
                    n.Elbow = new P2(x, y);
                    n.End = new P2(x + (side.Key ? -run : run), y);
                }
            }
            return res;
        }

        static string Text(AnnPart p, bool section)
        {
            switch (p.Type)
            {
                case "Bracket":
                    return string.IsNullOrWhiteSpace(p.Code) ? null : $"BKT. '{p.Code.Trim()}'";
                case "FlatBar":
                    return !section && p.Height > 0 && p.Width > 0 ? $"FB {N(p.Height, "0.#")}x{N(p.Width, "0.#")}" : null;
                case "FacePlate":
                    return section ? null : "FACE PLATE";
                case "ClosedPlate":
                    return section ? null : p.Length > 0 && p.Width > 0 && p.Height > 0
                        ? $"CLOSING PLATE\n{N(p.Length, "0")}x{N(p.Height, "0")}x{N(p.Width, "0.0")}" : "CLOSING PLATE";
                default:
                    return null;
            }
        }

        static string N(double v, string f) => v.ToString(f, CultureInfo.InvariantCulture);

        /// <summary>Cạnh dài nhất của tấm (vết cắt trước, không có ⇒ nét nhìn thấy): chỗ mũi tên chỉ vào giữa.</summary>
        static P2[] Longest(AnnPart p) =>
            (p.Cuts.Count > 0 ? p.Cuts.SelectMany(c => c.Select((q, j) => new[] { q, c[(j + 1) % c.Count] })) : p.Edges)
                .OrderByDescending(e => (e[1] - e[0]).Length).FirstOrDefault();
    }
}
