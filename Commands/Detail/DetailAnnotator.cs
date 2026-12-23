using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using MCG_3DPanel.Services.Detail;

namespace MCG_3DPanel.Commands.Detail
{
    /// <summary>Kích thước + ghi chú tấm tự động cho Detail Plan / View / Section (kỹ sư duyệt 2026-12-22): đưa kết quả cắt cho luật
    /// (<see cref="AnnInput"/>), vẽ ra Model Space ngoài block, Update giữ phần người dùng đã kéo / xoá.</summary>
    public static class DetailAnnotator
    {
        /// <summary>XData trên từng kích thước / ghi chú ("A", handle reference, khoá, chỗ đặt tự động) và trên reference ("K", handle của
        /// chính nó, mọi khoá đã vẽ). KHÁC <see cref="DetailWriter.App"/>: chữ mang app đó bị hiểu là nhãn DET.n.</summary>
        public const string App = "MCG3D_ANN";
        const double DimScale = 10;       // tờ detail 1:10 — 1261/1391 kích thước trên bản tay
        const double MoveTol = 1.0;       // mm: xê dịch quá mức này ⇒ người dùng đã kéo

        // ─── Dữ liệu vào ───────────────────────────────────────────────────────

        /// <summary>Detail Plan / View; <paramref name="basePt"/> = gốc block (toạ độ plan).</summary>
        public static AnnInput PlanInput(SectionResult r, IEnumerable<List<P2>> top, DetailRegion region, P2 basePt, double scale)
        {
            var shift = new P2(-basePt.X, -basePt.Y);
            return new AnnInput
            {
                Scale = scale > 0 ? scale : 1,
                Parts = Parts(r, shift),
                Top = (top ?? Enumerable.Empty<List<P2>>()).Select(l => l.Select(p => p + shift).ToList()).ToList(),
                Region = region.IsCircle ? DetailRegion.FromCircle(region.Center + shift, region.Radius)
                                         : new DetailRegion { Corners = region.Corners.Select(c => c + shift).ToArray() },
            };
        }

        /// <summary>Section; <paramref name="basePt"/> = gốc block (toạ độ section).</summary>
        public static AnnInput SectionInput(SectionResult r, SectionFrame f, P2 basePt) => new AnnInput
        {
            Section = true,
            Parts = Parts(r, new P2(-basePt.X, -basePt.Y)),
            Left = -basePt.X,
            Right = f.Length - basePt.X,
        };

        static List<AnnPart> Parts(SectionResult r, P2 shift)
        {
            var by = new Dictionary<string, AnnPart>(StringComparer.Ordinal);
            foreach (var s in r.Sizes)
                by[s.Handle] = new AnnPart { Handle = string.IsNullOrEmpty(s.Key) ? s.Handle : s.Key, Type = s.Type, Code = s.Code, Length = s.Length, Width = s.Width, Height = s.Height };
            foreach (var c in r.Cut)
                if (!c.Lengthwise && by.TryGetValue(c.Handle ?? "", out AnnPart p)) p.Cuts.Add(c.Outline.Select(q => q + shift).ToList());
            foreach (var e in r.Visible)
                if (!e.OnBoundary && by.TryGetValue(e.Handle ?? "", out AnnPart p)) p.Edges.AddRange(Straight(e.Curve, shift));
            return by.Values.Where(p => p.Cuts.Count > 0 || p.Edges.Count > 0).ToList();
        }

        static IEnumerable<P2[]> Straight(Curve c, P2 shift)
        {
            P2 At(Point3d p) => new P2(p.X, p.Y) + shift;
            if (c is Line l) yield return new[] { At(l.StartPoint), At(l.EndPoint) };
            else if (c is Polyline pl)
                for (int i = 0; i < pl.NumberOfVertices - (pl.Closed ? 0 : 1); i++)
                    if (Math.Abs(pl.GetBulgeAt(i)) < 1e-9)
                        yield return new[] { At(pl.GetPoint3dAt(i)), At(pl.GetPoint3dAt((i + 1) % pl.NumberOfVertices)) };
        }

        // ─── Vẽ mới ────────────────────────────────────────────────────────────

        /// <summary>1 đối tượng cần có trên bản vẽ (toạ độ cục bộ block). Ghi chú = 1 Leader Note (<see cref="MechNote"/>).</summary>
        sealed class Want
        {
            public string Key;
            public AnnDim Dim;
            public AnnNote Note;
            /// <summary>Chỗ đặt tự động, để lần Update sau biết người dùng đã kéo chưa.</summary>
            public P2 Auto => Dim != null ? (Dim.Vertical ? new P2(Dim.LineAt, 0) : new P2(0, Dim.LineAt)) : Note.Elbow;
        }

        static List<Want> Wanted(AnnInput i, ICollection<string> planKeys)
        {
            var res = new List<Want>();
            if (i == null) return res;
            var dims = DetailDimRules.For(i, planKeys);
            res.AddRange(dims.Select(d => new Want { Key = d.Key, Dim = d }));
            res.AddRange(DetailNoteRules.For(i, dims).Select(n => new Want { Key = n.Key, Note = n }));
            return res;
        }

        /// <summary>Vẽ kích thước + ghi chú cho reference <paramref name="br"/> vừa chèn, trong transaction con: lỗi ⇒ bỏ hết phần này, hình vẫn
        /// giữ, lý do vào <paramref name="notes"/>. Trả Y thấp nhất (WCS) để tiêu đề đặt dưới.</summary>
        public static double? Draw(Transaction tr, BlockReference br, AnnInput input, ICollection<string> planKeys, List<string> notes)
        {
            double? low = null;
            Guard(tr, notes, sub =>
            {
                var want = Wanted(input, planKeys);
                var made = want.SelectMany(w => Create(sub, br, w, notes)).ToList();
                foreach (Entity e in made)
                    try { double y = e.GeometricExtents.MinPoint.Y; if (low == null || y < low) low = y; }
                    catch (Autodesk.AutoCAD.Runtime.Exception) { }
                SetKnown(sub, br, want.Select(w => w.Key));
            });
            return low;
        }

        static void Guard(Transaction tr, List<string> notes, Action<Transaction> act)
        {
            using (Transaction sub = tr.TransactionManager.StartTransaction())
            {
                try { act(sub); sub.Commit(); }
                catch (System.Exception ex) { sub.Abort(); notes.Add("dimensions and part notes were not drawn: " + ex.Message); }
            }
        }

        /// <summary><paramref name="elbow"/> (WCS) = chỗ đặt ghi chú thay cho chỗ tự động.</summary>
        static List<Entity> Create(Transaction tr, BlockReference br, Want w, List<string> notes, P2? elbow = null)
        {
            Database db = br.Database;
            if (w.Note != null)
            {
                P2 head = Flat(Wcs(br, w.Note.Head));
                List<Entity> made = MechNote.Place(tr, db, head, elbow ?? Flat(Wcs(br, w.Note.Elbow)), w.Note.Text,
                    elbow == null ? w.Note.Left : elbow.Value.X < head.X, DimScale, DetailComposer.AM5, notes);
                string[] pieces = AnnUpdateRules.OldPieces(w.Key);   // leader + chữ rời: mỗi mảnh 1 khoá
                for (int k = 0; k < made.Count; k++) Mark(tr, made[k], br, w, made.Count == 1 ? w.Key : pieces[k]);
                return made;
            }
            var d = new RotatedDimension();
            d.SetDatabaseDefaults(db);
            d.Layer = DetailComposer.AM5;
            d.DimensionStyle = Style(tr, db);
            Set(d, br, w.Dim);
            var ms = (BlockTableRecord)tr.GetObject(br.OwnerId, OpenMode.ForWrite);
            ms.AppendEntity(d);
            tr.AddNewlyCreatedDBObject(d, true);
            // Override SAU khi vào bản vẽ (như Plan View)
            d.Dimscale = DimScale;
            d.Dimlfac = 1 / Factor(br);
            Mark(tr, d, br, w, w.Key);
            return new List<Entity> { d };
        }

        static ObjectId Style(Transaction tr, Database db)
        {
            ObjectId id = SymbolTables.Live((DimStyleTable)tr.GetObject(db.DimStyleTableId, OpenMode.ForRead), "AM_ISO");
            return id.IsNull ? db.Dimstyle : id;
        }

        static double Factor(BlockReference br) => Math.Abs(br.ScaleFactors.X) > 1e-9 ? Math.Abs(br.ScaleFactors.X) : 1;

        static Point3d Wcs(BlockReference br, P2 p) => new Point3d(p.X, p.Y, 0).TransformBy(br.BlockTransform);

        static P2 Flat(Point3d p) => new P2(p.X, p.Y);

        static P2 Local(BlockReference br, Point3d p)
        {
            Point3d q = p.TransformBy(br.BlockTransform.Inverse());
            return new P2(q.X, q.Y);
        }

        static void Set(RotatedDimension d, BlockReference br, AnnDim a)
        {
            d.Rotation = br.Rotation + (a.Vertical ? Math.PI / 2 : 0);
            d.XLine1Point = Wcs(br, a.A);
            d.XLine2Point = Wcs(br, a.B);
            d.DimLinePoint = Wcs(br, a.Vertical ? new P2(a.LineAt, a.B.Y) : new P2(a.B.X, a.LineAt));
            // Chữ người dùng tự gõ thì giữ
            if (d.DimensionText == "" || d.DimensionText == "<>" || d.DimensionText == "(<>)") d.DimensionText = a.Reference ? "(<>)" : "";
        }

        // ─── Update Details ────────────────────────────────────────────────────

        /// <summary>Khoá đã vẽ cho reference này; null ⇒ hình vẽ trước khi có tính năng, hoặc bản sao (Update không thêm gì).</summary>
        public static List<string> Known(BlockReference br)
        {
            var s = Strings(br);
            return s == null || s.Count < 2 || s[0] != "K" || s[1] != br.Handle.ToString() ? null
                : s.Skip(2).Where(k => !k.StartsWith("@", StringComparison.Ordinal)).ToList();
        }

        /// <summary>Hình đã dời bao xa từ lần vẽ / Update trước. Người dùng dời riêng khối hình ⇒ kích thước nằm lại chỗ cũ, không phải do kéo
        /// tay: Update đưa về cạnh hình.</summary>
        static Vector3d ViewShift(BlockReference br)
        {
            string at = Strings(br)?.FirstOrDefault(k => k.StartsWith("@", StringComparison.Ordinal));
            var xy = at?.Substring(1).Split(',').Select(Num).ToArray();
            return xy == null || xy.Length != 2 || xy.Any(double.IsNaN) ? default
                : new Vector3d(br.Position.X - xy[0], br.Position.Y - xy[1], 0);
        }

        /// <summary>Kích thước / ghi chú của tool trong Model Space, theo handle reference.</summary>
        public static ILookup<string, ObjectId> Collect(Transaction tr, Database db)
        {
            var res = new List<(string Owner, ObjectId Id)>();
            var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
            foreach (ObjectId id in ms)
            {
                DBObject o = tr.GetObject(id, OpenMode.ForRead);
                if (!(o is Dimension || MechNote.Is(o) || o is MText || o is Leader)) continue;
                var s = Strings(o);
                if (s != null && s.Count >= 5 && s[0] == "A") res.Add((s[1], id));
            }
            return res.ToLookup(r => r.Owner, r => r.Id, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>Cập nhật theo 3D mới: chỉ đụng đối tượng của tool; giữ chỗ người dùng đã kéo, không vẽ lại cái đã xoá.
        /// <paramref name="input"/> null (section rỗng) ⇒ xoá hết. Trả true nếu có thêm / xoá kích thước hay ghi chú.</summary>
        public static bool Update(Transaction tr, BlockReference br, AnnInput input, ICollection<string> planKeys, IEnumerable<ObjectId> mine,
            List<string> notes)
        {
            var known = Known(br);
            if (known == null) return false;
            bool diff = false;
            Guard(tr, notes, sub =>
            {
                Vector3d shift = ViewShift(br);
                var live = new Dictionary<string, (Entity E, bool Moved)>(StringComparer.Ordinal);
                foreach (ObjectId id in mine.Where(x => !x.IsErased).OrderBy(x => x.Handle.Value))
                {
                    var e = (Entity)sub.GetObject(id, OpenMode.ForWrite, false, true);
                    var s = Strings(e);
                    if (!live.ContainsKey(s[2])) live[s[2]] = (e, Moved(br, e, s, default) && Moved(br, e, s, shift));   // trùng khoá = bản sao người dùng chép ⇒ không đụng
                }
                var want = Wanted(input, planKeys);
                var by = want.ToDictionary(w => w.Key, StringComparer.Ordinal);
                foreach (var (action, key) in AnnUpdateRules.Plan(known, live.Select(l => (l.Key, l.Value.Moved)), want.Select(w => w.Key)))
                {
                    diff |= action == AnnAction.Add || action == AnnAction.Erase;
                    switch (action)
                    {
                        case AnnAction.Add: Create(sub, br, by[key], notes, OldElbow(live, key)); break;
                        case AnnAction.Erase: live[key].E.Erase(); break;
                        case AnnAction.Refresh: Refresh(sub, br, live[key].E, by[key], false); break;
                        case AnnAction.KeepPlace: Refresh(sub, br, live[key].E, by[key], true); break;
                    }
                }
                SetKnown(sub, br, AnnUpdateRules.Known(known, want.Select(w => w.Key)));
            });
            return diff;
        }

        /// <summary>Điểm gãy của leader kiểu cũ mà người dùng đã kéo (WCS); chưa kéo / không có ⇒ null.</summary>
        static P2? OldElbow(Dictionary<string, (Entity E, bool Moved)> live, string key) =>
            live.TryGetValue(AnnUpdateRules.OldPieces(key)[0], out var old) && old.Moved && old.E is Leader l && l.NumVertices > 1
                ? Flat(l.VertexAt(1)) : (P2?)null;

        /// <summary>Đưa về số / chỗ mới; <paramref name="keepPlace"/> ⇒ chỉ đổi điểm đo, giữ đường kích thước / chữ ở chỗ người dùng đặt.</summary>
        static void Refresh(Transaction tr, BlockReference br, Entity e, Want w, bool keepPlace)
        {
            if (e is RotatedDimension d && w.Dim != null)
            {
                Point3d line = d.DimLinePoint, text = d.TextPosition;
                bool free = !d.UsingDefaultTextPosition;
                Set(d, br, w.Dim);
                if (keepPlace)
                {
                    d.DimLinePoint = line;
                    if (free) d.TextPosition = text;
                }
            }
            else if (w.Note != null && MechNote.Is(e) && MechNote.Points(e, out P2 head, out P2 elbow, out _))
            {
                MechNote.MovePoint(e, head, Flat(Wcs(br, w.Note.Head)));
                if (!keepPlace) MechNote.MovePoint(e, elbow, Flat(Wcs(br, w.Note.Elbow)));
            }
            if (!keepPlace) Mark(tr, e, br, w, w.Key);
        }

        static bool Moved(BlockReference br, Entity e, List<string> s, Vector3d shift)
        {
            P2 auto = new P2(Num(s[3]), Num(s[4]));
            double tol = MoveTol / Factor(br);
            switch (e)
            {
                case RotatedDimension d:
                    P2 at = Local(br, d.DimLinePoint + shift);
                    bool vertical = s[2].StartsWith("V|", StringComparison.Ordinal);
                    return !d.UsingDefaultTextPosition || Math.Abs(vertical ? at.X - auto.X : at.Y - auto.Y) > tol;
                case Leader l:   // leader + chữ rời
                    return l.NumVertices != 3 || (Local(br, l.VertexAt(1) + shift) - auto).Length > tol;
                default:
                    return !MechNote.Is(e) || !MechNote.Points(e, out _, out P2 elbow, out bool simple) || !simple
                        || (Local(br, new Point3d(elbow.X, elbow.Y, 0) + shift) - auto).Length > tol;
            }
        }

        // ─── XData ─────────────────────────────────────────────────────────────

        static double Num(string s) =>
            double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double v) ? v : double.NaN;

        static string N(double v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

        static void Mark(Transaction tr, Entity e, BlockReference br, Want w, string key)
        {
            P2 a = w.Auto;
            Write(tr, e, new[] { "A", br.Handle.ToString(), key, N(a.X), N(a.Y) });
        }

        static void SetKnown(Transaction tr, BlockReference br, IEnumerable<string> keys) =>
            Write(tr, br, new[] { "K", br.Handle.ToString(), $"@{N(br.Position.X)},{N(br.Position.Y)}" }.Concat(keys));

        static void Write(Transaction tr, DBObject o, IEnumerable<string> strings)
        {
            DetailWriter.EnsureRegApp(tr, o.Database, App);
            if (!o.IsWriteEnabled) o.UpgradeOpen();
            var vals = new[] { new TypedValue((int)DxfCode.ExtendedDataRegAppName, App) }
                .Concat(strings.Select(s => new TypedValue((int)DxfCode.ExtendedDataAsciiString, s)));
            using (var rb = new ResultBuffer(vals.ToArray())) o.XData = rb;
        }

        static List<string> Strings(DBObject o)
        {
            ResultBuffer rb = o.GetXDataForApplication(App);
            if (rb == null) return null;
            using (rb)
                return rb.AsArray().Where(v => v.TypeCode == (int)DxfCode.ExtendedDataAsciiString).Select(v => (string)v.Value).ToList();
        }
    }
}
