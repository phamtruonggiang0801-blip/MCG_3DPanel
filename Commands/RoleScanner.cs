using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using MCG_3DPanel.Services;
using MCG_3DPanel.Services.Classify;

namespace MCG_3DPanel.Commands
{
    /// <summary>Phía AutoCAD của dropdown vai trò trên tab Input (spec 2026-11-20 block-roles): quét part của block panel, đường dẫn để
    /// làm sáng 1 block, chọn 1 nét trên bản vẽ. Chỉ đọc bản vẽ.</summary>
    public static class RoleScanner
    {
        /// <summary>Part của block panel (chuỗi block chứa + layer + kích thước) để chọn / liệt kê vai trò.</summary>
        public static List<RolePart> Scan(Transaction tr, BlockReference panelRef)
        {
            var all = new List<PanelPart>();
            PartCollector.Collect(tr, panelRef, panelRef.BlockTransform, all);
            return all.Select(ClassificationService.ToRolePart).ToList();
        }

        /// <summary>Đường dẫn highlight (reference panel → … → entity) của mọi entity nằm trong block <paramref name="blockName"/> (cả block lồng
        /// bên trong nó), lần chèn đầu tiên.</summary>
        public static List<ObjectId[]> PathsOf(Transaction tr, BlockReference panelRef, string blockName)
        {
            var res = new List<ObjectId[]>();
            if (string.IsNullOrEmpty(blockName)) return res;
            var seen = new HashSet<ObjectId>();
            Walk((BlockTableRecord)tr.GetObject(panelRef.BlockTableRecord, OpenMode.ForRead),
                 new List<ObjectId> { panelRef.ObjectId }, string.Equals(PartCollector.GetName(tr, panelRef), blockName, StringComparison.OrdinalIgnoreCase), 0);
            return res;

            void Walk(BlockTableRecord btr, List<ObjectId> prefix, bool inside, int depth)
            {
                if (depth > 16 || res.Count > 5000) return;
                foreach (ObjectId id in btr)
                {
                    var ent = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (ent == null) continue;
                    if (ent is BlockReference br)
                    {
                        bool now = inside || string.Equals(PartCollector.GetName(tr, br), blockName, StringComparison.OrdinalIgnoreCase);
                        if (!now && !seen.Add(br.BlockTableRecord)) continue;   // ngoài block cần tìm: mỗi định nghĩa duyệt 1 lần
                        Walk((BlockTableRecord)tr.GetObject(br.BlockTableRecord, OpenMode.ForRead), new List<ObjectId>(prefix) { br.ObjectId }, now, depth + 1);
                        if (now && !inside && res.Count > 0) return;          // lần chèn đầu tiên là đủ
                        continue;
                    }
                    if (inside) res.Add(new List<ObjectId>(prefix) { id }.ToArray());
                }
            }
        }

        /// <summary>Hỏi người dùng bấm 1 nét trong block panel <paramref name="panelRef"/>; trả chuỗi tên block (panel → block chứa trực tiếp).
        /// Esc ⇒ null, <paramref name="error"/> null; nét ngoài panel ⇒ null + lỗi.</summary>
        public static List<string> PickChain(Document doc, ObjectId panelRef, string role, out string error)
        {
            error = null;
            // Chung cờ với Pick của Result / Naming (checklist H8): bấm Pick lần 2 khi prompt còn mở ⇒ báo, không lồng prompt.
            if (CadPick.IsPicking) { error = "Already picking — finish it in the drawing first (Enter = done, Esc = clear)."; return null; }
            PromptNestedEntityResult r;
            CadPick.IsPicking = true;
            try
            {
                try { Autodesk.AutoCAD.Internal.Utils.SetFocusToDwgView(); }
                catch (System.Exception ex) { System.Diagnostics.Debug.WriteLine("[MCG_3DPanel] SetFocusToDwgView: " + ex.Message); }
                r = doc.Editor.GetNestedEntity(new PromptNestedEntityOptions($"\nPick an object of the {role} block: "));
            }
            finally { CadPick.IsPicking = false; }
            if (r.Status != PromptStatus.OK) return null;
            ObjectId[] containers = r.GetContainers();   // trong cùng → ngoài cùng
            if (containers.Length == 0 || containers[containers.Length - 1] != panelRef)
            {
                error = "That object is not inside the panel block.";
                return null;
            }
            using (Transaction tr = doc.Database.TransactionManager.StartOpenCloseTransaction())
                return Enumerable.Reverse(containers).Select(id => PartCollector.GetName(tr, (BlockReference)tr.GetObject(id, OpenMode.ForRead))).ToList();
        }
    }
}
