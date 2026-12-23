using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using MCG_3DPanel.Commands;
using MCG_3DPanel.Services.Classify;
using MCG_3DPanel.Services.Corrections;
using AcadApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace MCG_3DPanel.UI
{
    /// <summary>Nhóm "BLOCK ROLES" của tab Input (spec 2026-11-20 block-roles): 3 dropdown vai trò (lọc theo nội dung + tóm tắt), Pick trên
    /// bản vẽ, rê chuột / chọn ⇒ block sáng; đổi ⇒ ghi MCG3D_ROLES lên block panel ở bản 2D, chờ Build. Không để lọt exception.</summary>
    public partial class PanelInputView
    {
        /// <summary>Panel (con trỏ Database : handle định nghĩa) có vai trò vừa đổi, chưa Build lại.</summary>
        private static readonly HashSet<string> RolesWaiting = new HashSet<string>();

        private Document _roleDoc;
        private ObjectId _rolePanelRef;
        private List<RolePart> _roleParts = new List<RolePart>();
        private RoleSet _roles;
        private bool _loadingRoles;

        private string RoleKey() => _rolePanelRef.IsNull ? "" : $"{_rolePanelRef.Database.UnmanagedObject.ToInt64():X}:{PanelBtr().Handle}";

        private ObjectId PanelBtr()
        {
            using (Transaction tr = _roleDoc.Database.TransactionManager.StartOpenCloseTransaction())
                return ((BlockReference)tr.GetObject(_rolePanelRef, OpenMode.ForRead)).BlockTableRecord;
        }

        /// <summary>Nạp nhóm vai trò cho bản vẽ 2D <paramref name="doc"/> (null / không có panel ⇒ ẩn).</summary>
        /// <summary>1 panel trong bản vẽ (ô chọn khi có nhiều panel).</summary>
        private sealed class RolePanel { public ObjectId Ref { get; set; } public string Name { get; set; } }

        /// <summary>Handle reference panel người dùng chọn lần trước (giữ khi nạp lại).</summary>
        private string _rolePanelHandle;

        public void ShowRoles(Document doc)
        {
            try
            {
                _roleDoc = null; _rolePanelRef = ObjectId.Null;
                if (doc == null) { GrpRoles.Visibility = System.Windows.Visibility.Collapsed; return; }
                var panels = new List<RolePanel>();
                using (Transaction tr = doc.Database.TransactionManager.StartOpenCloseTransaction())
                {
                    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(doc.Database), OpenMode.ForRead);
                    foreach (ObjectId id in ms)
                        if (tr.GetObject(id, OpenMode.ForRead) is BlockReference br && PanelBlocks.IsPanel(tr, br))
                            panels.Add(new RolePanel { Ref = id, Name = PartCollector.GetName(tr, br) });
                }
                if (panels.Count == 0) { GrpRoles.Visibility = System.Windows.Visibility.Collapsed; return; }
                // Nhiều panel (review 2026-11-23): ô chọn panel; giữ panel đã chọn lần trước nếu còn.
                var pick = panels.FirstOrDefault(p => p.Ref.Handle.ToString() == _rolePanelHandle) ?? panels[0];
                _rolePanelHandle = pick.Ref.Handle.ToString();
                _loadingRoles = true;
                try
                {
                    CmbRolePanel.ItemsSource = panels;
                    CmbRolePanel.SelectedItem = pick;
                    CmbRolePanel.Visibility = panels.Count > 1 ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
                }
                finally { _loadingRoles = false; }
                LoadRolePanel(doc, pick);
            }
            catch (System.Exception ex)
            {
                GrpRoles.Visibility = System.Windows.Visibility.Collapsed;
                SetStatus("The block roles could not be read: " + ex.Message, error: true);
            }
        }

        private void CmbRolePanel_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingRoles || !(CmbRolePanel.SelectedItem is RolePanel p)) return;
            var doc = AcadApp.DocumentManager.MdiActiveDocument;
            if (doc == null || p.Ref.Database != doc.Database) return;
            try { _rolePanelHandle = p.Ref.Handle.ToString(); LoadRolePanel(doc, p); }
            catch (System.Exception ex) { SetStatus("The block roles could not be read: " + ex.Message, error: true); }
        }

        /// <summary>Nạp vai trò của 1 panel vào 3 dropdown; tiêu đề nhóm ghi tên panel.</summary>
        private void LoadRolePanel(Document doc, RolePanel panel)
        {
            {
                RoleSet saved;
                using (Transaction tr = doc.Database.TransactionManager.StartOpenCloseTransaction())
                {
                    var br = (BlockReference)tr.GetObject(panel.Ref, OpenMode.ForRead);
                    _roleParts = RoleScanner.Scan(tr, br);
                    saved = RoleSet.FromJson(CorrectionXRecord.Read(tr, br.BlockTableRecord, CorrectionXRecord.RolesKey));
                }
                GrpRoles.Header = "BLOCK ROLES — " + panel.Name.Replace("_", "__");   // WPF: "_" đơn là phím tắt, bị nuốt mất
                _roleDoc = doc;
                _rolePanelRef = panel.Ref;
                _roles = BlockRoles.Resolve(saved, _roleParts, out string note);
                _loadingRoles = true;
                try
                {
                    Fill(CmbRoleTop, Role.TopPlate, _roles.TopPlate, false);
                    Fill(CmbRoleStructure, Role.Structure, _roles.Structure, false);
                    Fill(CmbRoleLashing, Role.LashingHole, _roles.LashingHole, true);
                }
                finally { _loadingRoles = false; }
                ShowRolesNote(note);
                GrpRoles.Visibility = System.Windows.Visibility.Visible;
            }
        }

        private void Fill(ComboBox cmb, Role role, string current, bool allowNone)
        {
            var items = BlockRoles.Candidates(role, _roleParts);
            if (!string.IsNullOrEmpty(current) && !items.Any(c => string.Equals(c.Block, current, StringComparison.OrdinalIgnoreCase)))
                items.Insert(0, new RoleCandidate { Block = current, Summary = "current" });
            if (allowNone) items.Add(new RoleCandidate { Block = null, Summary = "None" });
            cmb.ItemsSource = items;
            cmb.SelectedItem = items.FirstOrDefault(c => string.Equals(c.Block, current, StringComparison.OrdinalIgnoreCase))
                               ?? (allowNone ? items.Last() : items.FirstOrDefault());
        }

        private void ShowRolesNote(string extra)
        {
            var parts = new List<string>();
            if (extra != null) parts.Add(extra);
            if (RolesWaiting.Contains(RoleKey())) parts.Add("Block roles changed — press Build 3D (Update) to rebuild with them.");
            TxtRolesNote.Text = string.Join(" ", parts);
            TxtRolesNote.Visibility = parts.Count > 0 ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
        }

        private void CmbRole_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingRoles || _roleDoc == null || !(sender is ComboBox cmb) || !(cmb.SelectedItem is RoleCandidate c)) return;
            try
            {
                var next = new RoleSet { TopPlate = _roles.TopPlate, Structure = _roles.Structure, LashingHole = _roles.LashingHole };
                switch (cmb.Tag as string)
                {
                    case "TopPlate": next.TopPlate = c.Block; break;
                    case "Structure": next.Structure = c.Block; break;
                    default: next.LashingHole = c.Block; break;
                }
                if (RoleSet.ToJson(next) == RoleSet.ToJson(_roles)) return;
                if (string.Equals(next.TopPlate, next.Structure, StringComparison.OrdinalIgnoreCase))
                {
                    SetStatus("Top Plate and Structure must be different blocks.", error: true);
                    ShowRoles(_roleDoc);   // trả dropdown về giá trị cũ
                    return;
                }
                string err = Remote3DSession.Busy(_roleDoc);
                if (err == null) using (_roleDoc.LockDocument()) err = PanelCommands.WriteRoles(_roleDoc.Database, PanelBtr(), next);
                if (err != null) { RevertRoles(); SetStatus(err, error: true); return; }
                _roles = next;
                RolesWaiting.Add(RoleKey());
                ShowRolesNote(null);
                Highlight(c.Block);
                SetStatus("Block roles changed — press Build 3D to rebuild with them (save the drawing when asked).");
            }
            catch (System.Exception ex)
            {
                RevertRoles();
                SetStatus("The block roles could not be changed: " + ex.Message, error: true);
            }
        }

        /// <summary>Không lưu được ⇒ dropdown về đúng giá trị đang lưu trong bản vẽ (checklist A5/E5). Không ném.</summary>
        private void RevertRoles()
        {
            try { if (_roleDoc != null) ShowRoles(_roleDoc); }
            catch (System.Exception ex) { System.Diagnostics.Debug.WriteLine("[MCG_3DPanel] RevertRoles: " + ex.Message); }
        }

        private void RoleItem_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if ((sender as ComboBoxItem)?.DataContext is RoleCandidate c) Highlight(c.Block);
        }

        /// <summary>Đóng danh sách (chọn hay không) ⇒ sáng lại block ĐANG chọn, không giữ block rê chuột cuối cùng.</summary>
        private void CmbRole_DropDownClosed(object sender, EventArgs e)
        {
            if (_roleDoc == null || !(sender is ComboBox cmb)) return;
            Highlight((cmb.SelectedItem as RoleCandidate)?.Block);
        }

        /// <summary>Bản vẽ đang hiện vai trò bị đóng ⇒ quên nó và bỏ đánh dấu "chờ Build" của nó (con trỏ Database có thể bị bản vẽ sau
        /// dùng lại ⇒ không được để ghi chú cũ hiện nhầm). Không ném.</summary>
        internal void ForgetRoles(Database db)
        {
            if (db == null) return;
            string prefix = $"{db.UnmanagedObject.ToInt64():X}:";
            RolesWaiting.RemoveWhere(k => k.StartsWith(prefix, StringComparison.Ordinal));
            if (_roleDoc != null && _roleDoc.Database == db)
            {
                _roleDoc = null;
                _rolePanelRef = ObjectId.Null;
                _roleParts = new List<RolePart>();
                _rolePanelHandle = null;
                GrpRoles.Visibility = System.Windows.Visibility.Collapsed;
            }
        }

        /// <summary>Làm sáng mọi nét của block <paramref name="block"/> trong panel (không zoom). null ⇒ tắt.</summary>
        private void Highlight(string block)
        {
            try
            {
                if (_roleDoc == null || AcadApp.DocumentManager.MdiActiveDocument != _roleDoc || string.IsNullOrEmpty(block)) { EntityHighlighter.Clear(); return; }
                List<ObjectId[]> paths;
                using (Transaction tr = _roleDoc.Database.TransactionManager.StartOpenCloseTransaction())
                    paths = RoleScanner.PathsOf(tr, (BlockReference)tr.GetObject(_rolePanelRef, OpenMode.ForRead), block);
                if (paths.Count == 0) { EntityHighlighter.Clear(); return; }
                string err = EntityHighlighter.ShowMany(paths, new Extents3d(), zoom: false);
                if (err != null) SetStatus(err, error: true);
            }
            catch (System.Exception ex) { SetStatus("Could not highlight the block: " + ex.Message, error: true); }
        }

        private void BtnRolePick_Click(object sender, RoutedEventArgs e)
        {
            if (_roleDoc == null || !((sender as FrameworkElement)?.Tag is string tag)) return;
            try
            {
                Role role = tag == "TopPlate" ? Role.TopPlate : tag == "Structure" ? Role.Structure : Role.LashingHole;
                string label = tag == "TopPlate" ? "Top Plate" : tag == "Structure" ? "Structure" : "Lashing Hole";
                if (!string.IsNullOrEmpty(_roleDoc.CommandInProgress)) { SetStatus($"Finish or cancel the current command ({_roleDoc.CommandInProgress}) first.", error: true); return; }
                var chain = RoleScanner.PickChain(_roleDoc, _rolePanelRef, label, out string err);
                if (chain == null) { if (err != null) SetStatus(err, error: true); return; }
                string block = BlockRoles.FromPick(chain, role, _roles, _roleParts);
                if (block == null) { SetStatus($"That object is not in a block that can be the {label}.", error: true); return; }
                var cmb = role == Role.TopPlate ? CmbRoleTop : role == Role.Structure ? CmbRoleStructure : CmbRoleLashing;
                var item = (cmb.ItemsSource as IEnumerable<RoleCandidate>)?.FirstOrDefault(c => string.Equals(c.Block, block, StringComparison.OrdinalIgnoreCase));
                if (item != null) cmb.SelectedItem = item;   // SelectionChanged ghi + đánh dấu chờ Build
            }
            catch (System.Exception ex) { SetStatus("Pick failed: " + ex.Message, error: true); }
        }
    }
}
