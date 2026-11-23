using System;
using Autodesk.AutoCAD.DatabaseServices;
using MCG_3DPanel.Services.Classify;
using MCG_3DPanel.Services.Corrections;

namespace MCG_3DPanel.Commands
{
    /// <summary>Nhận block panel trên bản vẽ 2D KHÔNG cần tên (spec 2026-11-20 block-roles): định nghĩa block có MCG3D_ROLES (Build đã ghi)
    /// hoặc MCG3D_PENDING (sửa chờ), hoặc tên theo quy ước cũ "…_Assy". Chỉ đọc.</summary>
    public static class PanelBlocks
    {
        public static bool IsPanel(Transaction tr, BlockReference br)
        {
            if (br == null) return false;
            try
            {
                if (CorrectionXRecord.Read(tr, br.BlockTableRecord, CorrectionXRecord.RolesKey) != null) return true;
                if (CorrectionXRecord.Read(tr, br.BlockTableRecord, CorrectionXRecord.PendingKey) != null) return true;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception) { /* không đọc được XRecord ⇒ xét tên */ }
            string n = Services.Classify.PartCollector.GetName(tr, br);
            return n != null && n.Length > PanelNames.AssySuffix.Length && n.EndsWith(PanelNames.AssySuffix, StringComparison.Ordinal);
        }
    }
}
