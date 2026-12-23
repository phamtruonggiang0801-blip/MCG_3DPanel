using System;
using System.Collections.Generic;
using System.Linq;

namespace MCG_3DPanel.Services.Detail
{
    // ⚠️ File THUẦN C# — KHÔNG using Autodesk.* (link sang tests/MCG_3DPanel.Tests).

    /// <summary>1 kích thước ngang / dọc, toạ độ cục bộ block.</summary>
    public sealed class AnnDim
    {
        public string Key = "";       // bền qua các lần Update: hướng + 2 tấm
        public bool Vertical;         // đo theo Y
        public P2 A, B;               // 2 điểm gốc đường gióng
        public double LineAt;         // toạ độ đường kích thước (Y nếu ngang, X nếu dọc)
        internal List<P2> CornersA = new List<P2>(), CornersB = new List<P2>();   // góc của tấm được đo, để bắt điểm A, B
        public bool Reference;        // số đã có trên plan ⇒ "(<>)"
        public double Value => Math.Abs(Vertical ? B.Y - A.Y : B.X - A.X);
    }

    /// <summary>Chọn kích thước tự động theo LOẠI tấm (kỹ sư duyệt 2026-12-22, rút từ 629 kích thước trên 5 bản tay):
    /// Section = 1 chuỗi trên hình (mép Top Plate → tấm bị cắt → đầu tấm); Plan / View = mép Top Plate → tấm gần nhất.
    /// Không đo mép Flange / Face Plate → bản bụng và tấm → bản bụng: bản tay không có kích thước nào như vậy (0 / 150 số thử
    /// 2026-12-22). Chỉ đo tấm thẳng trục (tấm xiên bỏ qua).</summary>
    public static class DetailDimRules
    {
        public const string TopKey = "TOP";
        const double AxisTol = 0.6;         // mm: đoạn coi là vuông góc trục đo
        const double BoundaryTol = 1.0;     // mm: nằm trên biên vùng ⇒ không phải mép thật
        const double MaxThick = 45;         // mm: bề dày lớn nhất của 1 tấm đứng trên hình
        const double MinTall = 60;          // mm: vết cắt đứng tối thiểu trong section
        const double MinEnd = 200;          // mm: cạnh đứng coi là đầu tấm bụng
        const double Same = 1.0;            // mm: 2 vị trí trùng nhau
        const double EndClear = 25;         // mm: cạnh đứng sát tấm bị cắt ⇒ là chỗ tựa, không phải đầu tấm
        const double MinEdge = 40;          // mm: mép ngắn nhất được đo
        const double MaxEdge = 300;         // mm: section: mép boong → tấm đầu tiên xa nhất
        const double Bevel = 45;            // mm: 2 nét đứng của 1 đầu tấm vát dày
        const double MinOverlap = 20;
        const double MinGap = 10, MaxGap = 30;   // mm: đầu HP → lưng HP vuông góc
        // Đặt đường kích thước (tờ 1:10, chữ 3.5 mm)
        const double FirstRow = 100, RowStep = 80, CharW = 17, TextPad = 6, Outside = 50;   // CharW đo trên AM_ISO ở DIMSCALE 10

        static readonly HashSet<string> Uprights = new HashSet<string>(StringComparer.Ordinal)
            { "Web", "ClosedPlate", "GirderEnd", "HP", "FlatBar" };
        static readonly HashSet<string> Webs = new HashSet<string>(StringComparer.Ordinal) { "Web", "ClosedPlate", "GirderEnd" };

        /// <summary>Loại tấm được đo từ mép Top Plate trên Plan / View + khoảng xa nhất (mm): trên bản tay HP / FB / bracket luôn ≤ 100,
        /// xa hơn là tấm không thuộc mép đó.</summary>
        static readonly (string Type, double Max)[] EdgeTypes = { ("HP", 100), ("FlatBar", 100), ("Bracket", 100), ("ClosedPlate", 200) };

        static double U(P2 p, bool v) => v ? p.Y : p.X;   // toạ độ dọc trục đo
        static double W(P2 p, bool v) => v ? p.X : p.Y;   // toạ độ ngang trục đo

        /// <summary>1 vị trí đo được: mặt tấm / mép, chạy từ <c>Lo</c> tới <c>Hi</c> theo phương vuông góc trục đo.</summary>
        sealed class Spot
        {
            public string Key = "", Type = "";
            public double Near, Far;            // 2 mặt tấm theo trục đo (mép ⇒ bằng nhau)
            public double? Fixed;               // mặt chuẩn cố định (HP: lưng phẳng)
            public double Lo, Hi;
            public List<P2> Corners = new List<P2>();   // góc của tấm / 2 đầu mép
        }

        public static List<AnnDim> For(AnnInput i, ICollection<string> planKeys = null) =>
            i.Section ? Section(i, planKeys) : Plan(i);

        // ─── Section ───────────────────────────────────────────────────────────

        /// <summary>Chuỗi bắt đầu từ mép boong có tấm gần nhất (ưu tiên HP), đi vào trong: mép → tấm đầu tiên → các bản bụng bị cắt →
        /// đầu bản bụng nhìn thấy. Bracket, FB và Closing Plate ở giữa bỏ qua (bản tay cũng vậy). HP sát mép kia ⇒ đo tới HP rồi ra mép.</summary>
        static List<AnnDim> Section(AnnInput i, ICollection<string> planKeys)
        {
            var res = new List<AnnDim>();
            var all = i.Parts.SelectMany(Points).ToList();
            if (all.Count == 0) return res;
            double yTop = all.Max(p => p.Y);
            var top = i.Parts.Where(p => p.Type == "TopPlate").SelectMany(Points).ToList();
            double? left = null, right = null;   // mép boong thật (không phải chỗ hộp cắt đi ngang tấm boong)
            if (top.Count > 0 && top.Min(p => p.X) > i.Left + BoundaryTol) left = top.Min(p => p.X);
            if (top.Count > 0 && top.Max(p => p.X) < i.Right - BoundaryTol) right = top.Max(p => p.X);

            var cuts = i.Parts.Where(p => Uprights.Contains(p.Type)).SelectMany(p => p.Cuts.Select(c => Upright(p, c, false, MinTall)))
                .Where(s => s != null).ToList();
            // Tấm đầu tiên từ mép: HP, không có ⇒ bản bụng, không có ⇒ FB
            Spot First(double? edge) => edge == null ? null
                : cuts.Where(s => Math.Abs(Ref(s, edge.Value) - edge.Value) <= MaxEdge)
                    .OrderBy(s => s.Type == "HP" ? 0 : Webs.Contains(s.Type) ? 1 : 2)
                    .ThenBy(s => Math.Abs(Ref(s, edge.Value) - edge.Value)).FirstOrDefault();
            // Mép không có HP / bản bụng bị cắt ⇒ tấm NHÌN THẤY gần nhất (HP, Closing Plate, FB), cùng giới hạn như Plan
            Spot Near(double? edge)
            {
                Spot c = First(edge), s = c == null || c.Type == "FlatBar" ? Seen(i, edge) : null;
                return s == null || c != null && s.Type == "FlatBar" ? c : s;
            }
            Spot fl = Near(left), fr = Near(right);
            bool fromRight = fr != null && (fl == null || fr.Type == "HP" && fl.Type != "HP");
            int dir = fromRight ? -1 : 1;
            double? edge0 = fromRight ? right : fl != null ? left : null, edge1 = fromRight ? left : right;
            Spot first = fromRight ? fr : fl, last = fromRight ? fl : fr;
            if (last != null && last.Type != "HP") last = null;
            if (edge0 == null && cuts.Any(s => s.Type == "Web" || s.Type == "GirderEnd"))
            {
                // 2 đầu đều là nét gãy: bắt đầu từ HP (bị cắt hoặc nhìn thấy) gần 1 bản bụng bị cắt nhất, đi về phía bản bụng đó
                var pair = cuts.Where(s => s.Type == "HP").Concat(SeenSpots(i, "HP", i.Left))
                    .SelectMany(h => cuts.Where(s => s.Type == "Web" || s.Type == "GirderEnd").Select(w => (h, w, d: (w.Near + w.Far - h.Near - h.Far) / 2)))
                    .Where(x => Math.Abs(x.d) > MaxThick).OrderBy(x => Math.Abs(x.d)).FirstOrDefault();
                if (pair.h != null) { first = pair.h; dir = Math.Sign(pair.d); last = null; }
            }
            double from = edge0 ?? (dir > 0 ? i.Left : i.Right);

            var chain = new List<(double At, string Key, List<P2> Corners)>();
            void Put(double at, string key, List<P2> corners)
            {
                if (!chain.Any(c => Math.Abs(c.At - at) < Same)) chain.Add((at, key, corners));
            }
            if (edge0 != null) Put(edge0.Value, TopKey, top);
            if (first != null) Put(Ref(first, from), first.Key, first.Corners);
            // Bản bụng bị cắt đầu tiên sau đó; các tấm xa hơn đã có trên plan
            double at0 = first != null ? Ref(first, from) : from;
            var web = cuts.Where(s => (s.Type == "Web" || s.Type == "GirderEnd") && (Ref(s, from) - at0) * dir > Same)
                .OrderBy(s => Ref(s, from) * dir).FirstOrDefault();
            if (web != null && first?.Type != "Web" && first?.Type != "GirderEnd") { Put(Ref(web, from), web.Key, web.Corners); at0 = Ref(web, from); }

            // Đầu bản bụng: cạnh đứng dài, không tựa vào tấm bị cắt, không ở đầu hộp cắt; mép vát dày (2 nét sát nhau) ⇒ nét xa
            var ends = i.Parts.Where(p => p.Type == "Web" && p.Cuts.Count == 0)
                .SelectMany(p => Lines(p, false).Where(l => l.Hi - l.Lo >= MinEnd).Select(l => (l.At, Key: p.Handle + ":end", Corners: p.Edges
                    .Where(q => q.All(c => Math.Abs(c.X - l.At) < AxisTol)).SelectMany(q => q).ToList())))   // chỉ nét đứng nhìn thấy, không lấy góc bị che
                .Where(e => e.At > i.Left + BoundaryTol && e.At < i.Right - BoundaryTol)
                .Where(e => (e.At - at0) * dir > EndClear)
                .Where(e => !cuts.Any(s => e.At > s.Near - EndClear && e.At < s.Far + EndClear))
                .OrderByDescending(e => e.At * dir).ToList();
            if (first != null && edge0 != null && !cuts.Contains(first))
            {
                // Bản tay: Closing Plate → đầu bản bụng xa nhất, 1 số; HP / FB không kèm bản bụng bị cắt ⇒ chỉ số mép boong → tấm
                if (first.Type == "ClosedPlate") ends = ends.Take(1).ToList();
                else if (web == null) ends.Clear();
            }
            double? taken = null;
            foreach (var e in ends)
            {
                if (taken != null && Math.Abs(taken.Value - e.At) <= Bevel) continue;
                taken = e.At;
                Put(e.At, e.Key, e.Corners);
            }
            if (last != null) { Put(Ref(last, edge1.Value), last.Key, last.Corners); Put(edge1.Value, TopKey, top); }

            chain = chain.OrderBy(c => c.At * dir).ToList();
            for (int k = 0; k + 1 < chain.Count; k++)
            {
                string key = Key(false, chain[k].Key, chain[k + 1].Key);
                res.Add(new AnnDim
                {
                    Key = key, A = new P2(chain[k].At, yTop), B = new P2(chain[k + 1].At, yTop),
                    CornersA = chain[k].Corners, CornersB = chain[k + 1].Corners,
                    Reference = planKeys != null && planKeys.Any(q => Pair(q) == Pair(key)),
                });
            }
            Openings(res, i, yTop, top);
            Rows(res, all, i.Scale);
            return Unique(res);
        }

        /// <summary>Mép boong ở giữa hình (lỗ khoét, bậc) → đầu FB gần nhất (bản tay: 73).</summary>
        static void Openings(List<AnnDim> res, AnnInput i, double yTop, List<P2> top)
        {
            var tops = i.Parts.Where(p => p.Type == "TopPlate").ToList();
            var edges = tops.SelectMany(p => Lines(p, false).Select(l => l.At))
                .Concat(tops.SelectMany(p => p.Cuts).SelectMany(c => new[] { c.Min(q => q.X), c.Max(q => q.X) }))
                .Where(x => x > i.Left + BoundaryTol && x < i.Right - BoundaryTol).ToList();
            double max = EdgeTypes.First(t => t.Type == "FlatBar").Max;
            foreach (var g in edges.SelectMany(e => SeenSpots(i, "FlatBar", e).Select(s => (Edge: e, Spot: s, D: Math.Abs(s.Near - e))))
                         .Where(x => x.D > Same && x.D <= max).GroupBy(x => Math.Round(x.Spot.Near)))
            {
                var x = g.OrderBy(q => q.D).First();
                double a = Math.Min(x.Edge, x.Spot.Near), b = Math.Max(x.Edge, x.Spot.Near);
                // Mép đã đo, hoặc chồng 1 số ngắn đã có ⇒ bỏ
                if (res.Any(d => Math.Abs(d.A.X - x.Edge) < Same || Math.Abs(d.B.X - x.Edge) < Same
                    || d.Value <= max && Math.Min(d.A.X, d.B.X) < b - Same && Math.Max(d.A.X, d.B.X) > a + Same)) continue;
                res.Add(new AnnDim
                {
                    Key = Key(false, TopKey, x.Spot.Key), A = new P2(x.Edge, yTop), B = new P2(x.Spot.Near, yTop),
                    CornersA = top, CornersB = x.Spot.Corners,
                });
            }
        }

        /// <summary>Tấm nhìn thấy (không bị cắt) gần <paramref name="edge"/> nhất.</summary>
        static Spot Seen(AnnInput i, double? edge) => edge == null ? null
            : new[] { "HP", "ClosedPlate", "FlatBar" }.Select(type => SeenSpots(i, type, edge.Value)
                .Where(s => Math.Abs(s.Near - edge.Value) > Same && Math.Abs(s.Near - edge.Value) <= EdgeTypes.First(t => t.Type == type).Max)
                .OrderBy(s => Math.Abs(s.Near - edge.Value)).FirstOrDefault()).FirstOrDefault(s => s != null);

        /// <summary>Tấm nhìn thấy: nhìn từ cạnh (mỏng) ⇒ lưng HP / mặt xa Closing Plate; nhìn từ mặt ⇒ đầu tấm gần <paramref name="from"/>.
        /// HP và Closing Plate chỉ lấy khi nhìn từ cạnh, FB chỉ lấy đầu tấm nằm dọc hình.</summary>
        static IEnumerable<Spot> SeenSpots(AnnInput i, string type, double from)
        {
            foreach (var p in i.Parts.Where(p => p.Type == type && p.Cuts.Count == 0))
            {
                var lines = Lines(p, false).Where(l => l.Hi - l.Lo >= MinTall).ToList();
                if (lines.Count == 0) continue;
                double lo = lines.Min(l => l.At), hi = lines.Max(l => l.At);
                double x0 = Points(p).Min(q => q.X), x1 = Points(p).Max(q => q.X);
                bool thin = x1 - x0 <= MaxThick, loNear = Math.Abs(lo - from) < Math.Abs(hi - from);
                if (thin == (type == "FlatBar")) continue;
                double at = type == "HP" && x1 - hi > lo - x0 + Same ? lo : type == "HP" && lo - x0 > x1 - hi + Same ? hi
                    : loNear == thin ? hi : lo;
                yield return new Spot
                {
                    Key = p.Handle, Type = type, Near = at, Far = at, Fixed = at,
                    Corners = p.Edges.Where(q => q.All(c => Math.Abs(c.X - at) < AxisTol)).SelectMany(q => q).ToList(),
                };
            }
        }

        // ─── Plan / View ───────────────────────────────────────────────────────

        static List<AnnDim> Plan(AnnInput i)
        {
            var res = new List<AnnDim>();
            foreach (bool v in new[] { false, true })
            {
                var members = new List<Spot>();
                foreach (var p in i.Parts.Where(p => Uprights.Contains(p.Type) || p.Type == "Bracket"))
                    foreach (var c in p.Cuts)
                    {
                        var s = Upright(p, c, v, MinEdge);
                        if (s != null) members.Add(s);
                    }
                bool OnEdge(P2 a, P2 b) => i.Region != null && i.Region.DistanceToBoundary(a) < BoundaryTol && i.Region.DistanceToBoundary(b) < BoundaryTol
                    && i.Region.DistanceToBoundary((a + b) * 0.5) < BoundaryTol;   // cả điểm giữa: mép chạy suốt hình có 2 đầu trên biên

                // Mép Top Plate thật → tấm gần nhất của mỗi loại
                var edges = new List<Spot>();
                foreach (var l in i.Top)
                    for (int k = 0; k < l.Count; k++)
                    {
                        P2 a = l[k], b = l[(k + 1) % l.Count];
                        if (Math.Abs(U(a, v) - U(b, v)) > AxisTol || Math.Abs(W(a, v) - W(b, v)) < MinEdge || OnEdge(a, b)) continue;
                        edges.Add(Edge(TopKey, a, b, v));
                    }
                foreach (var e in edges)
                    foreach (var (type, max) in EdgeTypes)
                    {
                        var m = members.Where(s => s.Type == type && Overlap(e, s) >= MinOverlap).Select(s => (s, at: Ref(s, e.Near)))
                            .Where(x => Math.Abs(x.at - e.Near) > Same && Math.Abs(x.at - e.Near) <= max)
                            .OrderBy(x => Math.Abs(x.at - e.Near)).ToList();
                        if (m.Count > 0) Add(res, v, e, e.Near, m[0].s, m[0].at);
                    }
                Ends(res, members, i, v);
            }
            res = Unique(res);
            var pts = i.Top.SelectMany(l => l).Concat(i.Parts.SelectMany(Points)).ToList();
            if (pts.Count > 0) Rows(res, pts, i.Scale);
            return res;
        }

        /// <summary>Đầu HP chạy quá 1 HP vuông góc: từ đầu HP tới lưng phẳng HP kia (bản tay: 15 / 21).</summary>
        static void Ends(List<AnnDim> res, List<Spot> members, AnnInput i, bool v)
        {
            var cross = members.Where(s => s.Type == "HP").ToList();
            foreach (var p in i.Parts.Where(p => p.Type == "HP"))
                foreach (var c in p.Cuts)
                {
                    double u0 = c.Min(q => U(q, v)), u1 = c.Max(q => U(q, v)), w0 = c.Min(q => W(q, v)), w1 = c.Max(q => W(q, v));
                    if (w1 - w0 > MaxThick || u1 - u0 < MinEdge) continue;   // chỉ HP chạy dọc trục đo
                    foreach (double end in new[] { u0, u1 })
                    {
                        P2 mid = v ? new P2((w0 + w1) / 2, end) : new P2(end, (w0 + w1) / 2);
                        if (i.Region != null && i.Region.DistanceToBoundary(mid) < BoundaryTol) continue;   // biên vùng, không phải đầu thật
                        var b = cross.Where(s => s.Key != p.Handle && s.Fixed != null && Math.Min(s.Hi, w1) - Math.Max(s.Lo, w0) > -Same)
                            .Where(s => Math.Abs(s.Fixed.Value - end) >= MinGap && Math.Abs(s.Fixed.Value - end) <= MaxGap && s.Near > u0 && s.Far < u1)
                            .OrderBy(s => Math.Abs(s.Fixed.Value - end)).FirstOrDefault();
                        if (b != null) Add(res, v, new Spot { Key = p.Handle, Lo = w0, Hi = w1, Corners = c }, end, b, b.Fixed.Value);
                    }
                }
        }

        static void Add(List<AnnDim> res, bool v, Spot a, double ua, Spot b, double ub)
        {
            // Bỏ kích thước trùng 2 vị trí đã đo
            if (res.Any(d => d.Vertical == v && Math.Abs(Math.Min(U(d.A, v), U(d.B, v)) - Math.Min(ua, ub)) < Same
                                              && Math.Abs(Math.Max(U(d.A, v), U(d.B, v)) - Math.Max(ua, ub)) < Same)) return;
            double lo = Math.Max(a.Lo, b.Lo), hi = Math.Min(a.Hi, b.Hi), w = (lo + hi) / 2;
            P2 At(double u) => v ? new P2(w, u) : new P2(u, w);
            res.Add(new AnnDim { Key = Key(v, a.Key, b.Key), Vertical = v, A = At(ua), B = At(ub), CornersA = a.Corners, CornersB = b.Corners });
        }

        // ─── Đặt đường kích thước ──────────────────────────────────────────────

        /// <summary>Đường kích thước ngoài hình, phía gần tấm hơn (section luôn ở trên); số không lọt giữa 2 đường gióng ⇒ tính bề rộng
        /// chữ, đè nhau ⇒ lên hàng ngoài.</summary>
        static void Rows(List<AnnDim> dims, List<P2> pts, double scale)
        {
            double k = 1 / scale;
            double x0 = pts.Min(p => p.X), x1 = pts.Max(p => p.X), y0 = pts.Min(p => p.Y), y1 = pts.Max(p => p.Y);
            var rows = new Dictionary<(bool, bool, int), List<(double Lo, double Hi)>>();
            foreach (var d in dims.OrderBy(d => d.Value))
            {
                bool v = d.Vertical;
                double w = W(d.A, v), lo = v ? x0 : y0, hi = v ? x1 : y1;
                bool high = hi - w <= w - lo + Same;
                double a = Math.Min(U(d.A, v), U(d.B, v)), b = Math.Max(U(d.A, v), U(d.B, v));
                // Chữ không lọt giữa 2 đường gióng ⇒ AutoCAD đẩy mũi tên ra ngoài và chữ sang phía toạ độ lớn
                double text = (Math.Round(d.Value, 1).ToString("0.#").Length + (d.Reference ? 2 : 0)) * CharW * k;
                if (text + 2 * TextPad * k > b - a) { a -= Outside * k; b += Outside * k + text; }
                for (int r = 0; ; r++)
                {
                    if (!rows.TryGetValue((v, high, r), out var used)) rows[(v, high, r)] = used = new List<(double, double)>();
                    if (used.Any(u => a < u.Hi - Same && b > u.Lo + Same)) continue;
                    used.Add((a, b));
                    d.LineAt = high ? hi + (FirstRow + r * RowStep) * k : lo - (FirstRow + r * RowStep) * k;
                    d.A = Corner(d.A, d.CornersA, v, d.LineAt);
                    d.B = Corner(d.B, d.CornersB, v, d.LineAt);
                    break;
                }
            }
        }

        /// <summary>Góc của tấm được đo nằm trên đường gióng, gần đường kích thước nhất: điểm đo bắt đúng góc như người vẽ (bản tay 93%
        /// Section, 86% Plan / View). Không có góc nào ở vị trí đó (cung, mép lượn) ⇒ giữ điểm tính.</summary>
        static P2 Corner(P2 at, List<P2> corners, bool v, double line)
        {
            var on = corners.Where(c => Math.Abs(U(c, v) - U(at, v)) <= AxisTol).ToList();
            return on.Count == 0 ? at : on.OrderBy(c => Math.Abs(W(c, v) - line)).ThenBy(c => Math.Abs(U(c, v) - U(at, v))).First();
        }

        // ─── Hình học ──────────────────────────────────────────────────────────

        static IEnumerable<P2> Points(AnnPart p) => p.Cuts.SelectMany(c => c).Concat(p.Edges.SelectMany(e => e));

        static Spot Edge(string key, P2 a, P2 b, bool v)
        {
            double u = (U(a, v) + U(b, v)) / 2;
            return new Spot { Key = key, Near = u, Far = u, Lo = Math.Min(W(a, v), W(b, v)), Hi = Math.Max(W(a, v), W(b, v)), Corners = { a, b } };
        }

        static double Overlap(Spot a, Spot b) => Math.Min(a.Hi, b.Hi) - Math.Max(a.Lo, b.Lo);

        /// <summary>Mặt đo của tấm nhìn từ <paramref name="from"/>: mặt chuẩn, không có ⇒ mặt xa.</summary>
        static double Ref(Spot s, double from) =>
            s.Fixed ?? (Math.Abs(s.Near - from) > Math.Abs(s.Far - from) ? s.Near : s.Far);

        /// <summary>Vết cắt là tấm mỏng vuông góc trục đo ⇒ 2 mặt; tấm xiên / tấm nằm dọc trục đo ⇒ null.</summary>
        static Spot Upright(AnnPart p, List<P2> cut, bool v, double minLong)
        {
            double a = cut.Min(q => U(q, v)), b = cut.Max(q => U(q, v)), lo = cut.Min(q => W(q, v)), hi = cut.Max(q => W(q, v));
            if (b - a > MaxThick || hi - lo < minLong || hi - lo < b - a) return null;
            var s = new Spot { Key = p.Handle, Type = p.Type, Near = a, Far = b, Lo = lo, Hi = hi, Corners = cut };
            if (p.Type == "HP") s.Fixed = Back(p, cut, v, a, b);
            return s;
        }

        /// <summary>Lưng phẳng của HP (mặt không có bầu): vết cắt cả tiết diện ⇒ cạnh dài nhất; chỉ cắt bụng ⇒ phía không có nét bầu.</summary>
        static double? Back(AnnPart p, List<P2> cut, bool v, double a, double b)
        {
            double Len(double at) => Enumerable.Range(0, cut.Count).Select(k => (cut[k], cut[(k + 1) % cut.Count]))
                .Where(e => Math.Abs(U(e.Item1, v) - at) < AxisTol && Math.Abs(U(e.Item2, v) - at) < AxisTol)
                .Sum(e => Math.Abs(W(e.Item1, v) - W(e.Item2, v)));
            double la = Len(a), lb = Len(b);
            if (Math.Abs(la - lb) > 5) return la > lb ? a : b;
            var us = Lines(p, v).Where(l => l.Hi - l.Lo >= MinEdge).Select(l => l.At).ToList();
            bool under = us.Any(u => u < a - Same && u > a - MaxThick), over = us.Any(u => u > b + Same && u < b + MaxThick);
            return under == over ? (double?)null : under ? b : a;
        }

        static List<(double At, double Lo, double Hi)> Lines(AnnPart p, bool v) =>
            p.Edges.Where(e => Math.Abs(U(e[0], v) - U(e[1], v)) < AxisTol)
                .Select(e => ((U(e[0], v) + U(e[1], v)) / 2, Math.Min(W(e[0], v), W(e[1], v)), Math.Max(W(e[0], v), W(e[1], v)))).ToList();

        // ─── Khoá ──────────────────────────────────────────────────────────────

        static string Key(bool v, string a, string b) => (v ? "V|" : "H|") + a + "|" + b;

        /// <summary>Cặp tấm của khoá, không kể hướng và thứ tự (section xoay so với plan).</summary>
        static string Pair(string key)
        {
            var p = key.Split('|', '~');
            return p.Length < 3 ? key : string.CompareOrdinal(p[1], p[2]) <= 0 ? p[1] + "|" + p[2] : p[2] + "|" + p[1];
        }

        static List<AnnDim> Unique(List<AnnDim> dims)
        {
            var n = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var d in dims)
            {
                n.TryGetValue(d.Key, out int k);
                n[d.Key] = k + 1;
                if (k > 0) d.Key += "~" + (k + 1);
            }
            return dims;
        }
    }
}
