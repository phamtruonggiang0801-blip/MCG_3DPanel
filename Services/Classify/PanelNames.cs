using System;

namespace MCG_3DPanel.Services.Classify
{
    // ⚠️ File THUẦN C# — KHÔNG using Autodesk.*.

    /// <summary>Tên panel từ tên block panel (spec 2026-11-20 block-roles): bỏ đuôi "_Assy" nếu có — block không theo quy ước giữ nguyên tên.</summary>
    public static class PanelNames
    {
        public const string AssySuffix = "_Assy";

        public static string Panel(string blockName)
        {
            string n = blockName ?? "";
            return n.Length > AssySuffix.Length && n.EndsWith(AssySuffix, StringComparison.Ordinal) ? n.Substring(0, n.Length - AssySuffix.Length) : n;
        }
    }
}
