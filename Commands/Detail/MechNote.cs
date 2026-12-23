using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using MCG_3DPanel.Services.Detail;

namespace MCG_3DPanel.Commands.Detail
{
    /// <summary>Leader Note của AutoCAD Mechanical (AMNOTE, đối tượng AMDTNOTE) như bản vẽ tay — 1 đối tượng gồm mũi tên + đường dẫn + chữ.
    /// Không có API .NET ⇒ qua COM (SymBBAuto, IMcadNote). Cỡ chữ 3 × tỉ lệ, màu và mũi tên lấy từ tiêu chuẩn của bản vẽ.</summary>
    internal static class MechNote
    {
        const string Dxf = "AMDTNOTE", ComClass = "AmdtNote";
        // McadNoteAttachPointType / McadNoteAlignmentType, đọc từ Leader Note trên bản tay (2026-12-22)
        const int AttachOneLine = 9, AttachTwoLines = 10, AlignLeft = 0, AlignRight = 2, ArrowNone = 0;

        public static bool Is(DBObject o) => string.Equals(o.ObjectId.ObjectClass.DxfName, Dxf, StringComparison.OrdinalIgnoreCase);

        const string Refused = "MCG3D_NO_LEADER_NOTE";

        /// <summary>Leader Note; bản vẽ mà AutoCAD Mechanical không tạo được (CAS-0062241: AddCustomObject luôn lỗi, kỹ sư cũng vẽ tay bằng mũi
        /// tên thường) ⇒ leader + chữ rời, báo vào <paramref name="notes"/>. Trả 1 (Leader Note) hoặc 2 đối tượng (Leader, MText).</summary>
        public static List<Entity> Place(Transaction tr, Database db, P2 head, P2 elbow, string text, bool left, double scale, string layer,
            List<string> notes, bool arrow = true)
        {
            var doc = Application.DocumentManager.GetDocument(db);
            if (doc == null || !doc.UserData.ContainsKey(Refused))
                try
                {
                    return new List<Entity> { (Entity)tr.GetObject(Create(db, head, elbow, text, left, scale, layer, arrow), OpenMode.ForWrite) };
                }
                catch (COMException) when (doc != null) { doc.UserData[Refused] = true; }   // không thử lại mỗi ghi chú
            notes?.Add("this drawing does not accept Mechanical leader notes, so plain leaders with text were drawn");
            return Plain(tr, db, head, elbow, text, left, scale, layer, arrow);
        }

        static List<Entity> Plain(Transaction tr, Database db, P2 head, P2 elbow, string text, bool left, double scale, string layer, bool arrow)
        {
            var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
            double height = 3 * scale, dir = left ? -1 : 1;
            var t = new MText();
            t.SetDatabaseDefaults(db);
            t.Layer = layer;
            t.TextHeight = height;
            t.ColorIndex = 2;   // chữ vàng như Leader Note / chữ kích thước
            ObjectId style = SymbolTables.Live((TextStyleTable)tr.GetObject(db.TextStyleTableId, OpenMode.ForRead), "STANDARD");
            if (!style.IsNull) t.TextStyleId = style;
            t.Contents = text.Replace("\n", "\\P");
            t.Attachment = left ? AttachmentPoint.BottomRight : AttachmentPoint.BottomLeft;
            t.Location = new Point3d(elbow.X + dir * scale, elbow.Y + 0.8 * scale, 0);
            ms.AppendEntity(t);
            tr.AddNewlyCreatedDBObject(t, true);
            double width = t.ActualWidth;
            if (!(width > 0)) width = 0.8 * height * text.Split('\n').Max(s => s.Length);

            var ld = new Leader();
            ld.SetDatabaseDefaults(db);
            ld.Layer = layer;
            ld.AppendVertex(new Point3d(head.X, head.Y, 0));
            ld.AppendVertex(new Point3d(elbow.X, elbow.Y, 0));
            ld.AppendVertex(new Point3d(elbow.X + dir * (width + 2 * scale), elbow.Y, 0));
            ObjectId dim = SymbolTables.Live((DimStyleTable)tr.GetObject(db.DimStyleTableId, OpenMode.ForRead), "AM_ISO");
            if (!dim.IsNull) ld.DimensionStyle = dim;
            ld.HasArrowHead = arrow;
            ms.AppendEntity(ld);
            tr.AddNewlyCreatedDBObject(ld, true);
            ld.Dimscale = scale;   // override SAU khi vào bản vẽ (như Plan View)
            return new List<Entity> { ld, t };
        }

        /// <summary>Tạo trong Model Space (WCS), thuộc transaction đang mở. <paramref name="text"/> xuống dòng bằng \n;
        /// <paramref name="arrow"/> false ⇒ đường dẫn không mũi tên (nhãn DET trên bản tay: 23/23).</summary>
        static ObjectId Create(Database db, P2 head, P2 elbow, string text, bool left, double scale, string layer, bool arrow = true)
        {
            Document doc = Application.DocumentManager.GetDocument(db)
                ?? throw new InvalidOperationException("the drawing is not open in the editor");
            dynamic acad = doc.GetAcadDocument();
            dynamic n = acad.ModelSpace.AddCustomObject(ComClass);
            n.SetToDefaults();
            n.Scale = scale;
            n.AddLeader(new[] { head.X, head.Y, 0.0, elbow.X, elbow.Y, 0.0 });   // mũi tên trước
            n.CreateNoteText(text.Replace("\n", "\\P"));                        // sau AddLeader: chữ mới nằm đúng chỗ như bản tay
            n.LeaderAttachPoint = text.Contains('\n') ? AttachTwoLines : AttachOneLine;
            n.IsLeftOriented = left;
            n.TextAlignment = left ? AlignRight : AlignLeft;
            n.Landing = true;
            n.Layer = layer;
            if (!arrow)   // thuộc tính COM có chỉ số ⇒ InvokeMember
                ((object)n).GetType().InvokeMember("LeaderArrowType", System.Reflection.BindingFlags.SetProperty, null, (object)n, new object[] { 0, ArrowNone });
            return DBObject.FromAcadObject((object)n);
        }

        /// <summary>Mũi tên + điểm gãy (WCS); <paramref name="simple"/> = đúng 1 đường dẫn 2 điểm như lúc tạo. Không còn đường dẫn ⇒ false.</summary>
        public static bool Points(Entity e, out P2 head, out P2 elbow, out bool simple)
        {
            head = elbow = new P2(0, 0);
            simple = false;
            dynamic n = e.AcadObject;
            int count = (int)n.LeaderCount;
            if (count < 1) return false;
            // GetLeader trả các nhánh, mỗi nhánh x,y,z từ phía chữ ra mũi tên
            var branches = (object[])n.GetLeader(0, false);
            if (branches.Length == 0 || !(branches[0] is double[] c) || c.Length < 6) return false;
            elbow = new P2(c[0], c[1]);
            head = new P2(c[c.Length - 3], c[c.Length - 2]);
            simple = count == 1 && branches.Length == 1 && c.Length == 6;
            return true;
        }

        /// <summary>Dời 1 điểm của đường dẫn (WCS); dời điểm gãy thì chữ đi theo.</summary>
        public static void MovePoint(Entity e, P2 from, P2 to)
        {
            if ((to - from).Length < 1e-6) return;
            dynamic n = e.AcadObject;
            n.MoveLeaderNode(new[] { from.X, from.Y, 0.0 }, new[] { to.X, to.Y, 0.0 });
        }
    }
}
