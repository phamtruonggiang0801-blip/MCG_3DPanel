using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using MCG_3DPanel.Services.Classify;
using MCG_3DPanel.Services.Corrections;

namespace MCG_3DPanel.Commands
{
    /// <summary>Tìm block vai trò (Top Plate / Structure / Lashing Hole) trong cây block panel theo vai trò ĐÃ LƯU, không theo tên
    /// (spec 2026-11-20 block-roles). Chỉ đọc.</summary>
    public static class RoleLocator
    {
        /// <summary>1 định nghĩa block trong cây panel: tên hiệu dụng, id, transform từ hệ block đó lên hệ block panel (lần chèn đầu tiên),
        /// chuỗi tên block cha (từ panel xuống, không gồm chính nó).</summary>
        public sealed class Node
        {
            public string Name;
            public ObjectId BtrId;
            public Matrix3d ToPanel;
            public List<string> Parents;
        }

        /// <summary>Duyệt cây (DFS, mỗi định nghĩa 1 lần, sâu tối đa 16), gồm cả block panel (ToPanel = Identity).</summary>
        public static List<Node> Walk(Transaction tr, ObjectId panelBtr)
        {
            var res = new List<Node>();
            var seen = new HashSet<ObjectId>();
            var panel = (BlockTableRecord)tr.GetObject(panelBtr, OpenMode.ForRead);
            Visit(panelBtr, panel.Name, Matrix3d.Identity, new List<string>(), 0);
            return res;

            void Visit(ObjectId btrId, string name, Matrix3d toPanel, List<string> parents, int depth)
            {
                if (depth > 16 || !seen.Add(btrId)) return;
                res.Add(new Node { Name = name, BtrId = btrId, ToPanel = toPanel, Parents = parents });
                var btr = (BlockTableRecord)tr.GetObject(btrId, OpenMode.ForRead);
                foreach (ObjectId id in btr)
                {
                    if (!(tr.GetObject(id, OpenMode.ForRead) is BlockReference br)) continue;
                    Visit(br.BlockTableRecord, PartCollector.GetName(tr, br), toPanel * br.BlockTransform, new List<string>(parents) { name }, depth + 1);
                }
            }
        }

        /// <summary>Block tên <paramref name="name"/> (OrdinalIgnoreCase) trong cây; không có ⇒ null.</summary>
        public static Node Find(List<Node> tree, string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            foreach (var n in tree) if (string.Equals(n.Name, name, StringComparison.OrdinalIgnoreCase)) return n;
            return null;
        }

        /// <summary>Vai trò đã lưu trên định nghĩa block panel, còn khớp nội dung; chưa có / không khớp (bản vẽ build trước khi có vai trò,
        /// vai trò chưa lưu) ⇒ TỰ CHỌN theo nội dung như lúc Build — không quay về quy ước tên (review 2026-11-23).</summary>
        public static RoleSet Read(Transaction tr, BlockReference panelRef, string panel)
        {
            RoleSet saved = null;
            try { saved = RoleSet.FromJson(CorrectionXRecord.Read(tr, panelRef.BlockTableRecord, CorrectionXRecord.RolesKey)); }
            catch (Autodesk.AutoCAD.Runtime.Exception) { }
            try { return BlockRoles.Resolve(saved, RoleScanner.Scan(tr, panelRef), out _); }
            catch (System.Exception)
            {
                // Quét lỗi ⇒ vai trò đã lưu, hoặc quy ước tên cũ (an toàn hơn là không có gì).
                return saved ?? new RoleSet { TopPlate = panel + "_Top Plate", Structure = panel + "_Structure", LashingHole = panel + "_Lashing Hole" };
            }
        }

        /// <summary>Tên mọi block nằm trên đường từ block panel tới các block vai trò (block trung gian) — Detail đi xuyên qua chúng.</summary>
        public static HashSet<string> Containers(List<Node> tree, RoleSet roles)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string role in new[] { roles?.TopPlate, roles?.Structure, roles?.LashingHole })
            {
                var n = Find(tree, role);
                if (n != null) set.UnionWith(n.Parents);
            }
            return set;
        }
    }
}
