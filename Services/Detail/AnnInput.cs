using System;
using System.Collections.Generic;
using System.Linq;

namespace MCG_3DPanel.Services.Detail
{
    // ⚠️ File THUẦN C# — KHÔNG using Autodesk.* (link sang tests/MCG_3DPanel.Tests).

    /// <summary>Kích thước thật của 1 tấm (solid CHƯA cắt hộp): dài × rộng (dày) footprint × cao.</summary>
    public sealed class PartSize
    {
        public string Handle = "", Key = "", Type = "", Code = "";
        public double Length, Width, Height;
    }

    /// <summary>1 tấm trên hình, toạ độ cục bộ block detail.</summary>
    public sealed class AnnPart
    {
        /// <summary>Tên bền của tấm (<see cref="PartSize.Key"/>): thành khoá kích thước nên phải giữ qua các lần dựng lại 3D.</summary>
        public string Handle = "", Type = "", Code = "";
        public double Length, Width, Height;
        public List<List<P2>> Cuts = new List<List<P2>>();        // vết cắt (kín, không lặp điểm đầu)
        public List<P2[]> Edges = new List<P2[]>();               // đoạn thẳng nhìn thấy [A, B], không gồm nét biên
    }

    /// <summary>Dữ liệu để đặt kích thước + ghi chú cho 1 hình (Detail Plan / View / Section), toạ độ cục bộ block.</summary>
    public sealed class AnnInput
    {
        public bool Section;
        public double Scale = 1;      // tỉ lệ chèn block (Detail View): chữ và khoảng cách giữ cỡ trên giấy
        public List<AnnPart> Parts = new List<AnnPart>();
        public List<List<P2>> Top = new List<List<P2>>();         // Plan: mép Top Plate (đã cắt theo vùng)
        public DetailRegion Region;                               // Plan: vùng (toạ độ cục bộ)
        public double Left, Right;                                // Section: 2 đầu hộp cắt
    }
}
