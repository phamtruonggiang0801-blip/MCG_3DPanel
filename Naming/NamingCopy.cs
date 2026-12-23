using System.Globalization;

namespace MCG_3DPanel.Naming
{
    // ⚠️ File THUẦN C# — KHÔNG using Autodesk.* (link sang tests).

    /// <summary>Copy bảng Naming ra clipboard: đúng các cột đang hiển thị.</summary>
    public static class NamingCopy
    {
        public const string Header = "Panel\tName\tSize\tLength\tKind";

        public static string Row(string panel, string name, string size, double length, string kind)
            => string.Join("\t", panel, name, size, length.ToString("0", CultureInfo.InvariantCulture), kind);
    }
}
