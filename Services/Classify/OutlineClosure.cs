namespace MCG_3DPanel.Services.Classify
{
    // ⚠️ File THUẦN C# — KHÔNG using Autodesk.* (link sang tests).

    /// <summary>Polyline có <c>Closed=false</c> nhưng người vẽ đã tự khép vòng.</summary>
    public static class OutlineClosure
    {
        const double Rounding = 1e-3, MaxGap = 1.0, MaxGapPerLength = 1e-4;

        /// <summary><paramref name="gap"/> = khoảng cách đỉnh đầu – đỉnh cuối (mm), <paramref name="length"/> = chiều dài nét. Kín khi chỉ lệch làm
        /// tròn, hoặc hở không đáng kể so với một biên dài (boong 7D-14P <c>40A46</c>: 0.80 mm trên 44 m). Nét nhỏ của fitting hở 1 mm thật
        /// thì không.</summary>
        public static bool IsClosed(double gap, double length)
            => gap <= Rounding || (gap <= MaxGap && gap <= length * MaxGapPerLength);
    
        /// <summary>Polyline kín không có hình: dài 0, hoặc 2 đỉnh không ôm diện tích (BUG-02: 7D-16P <c>3EBFB</c>, 7D-17C <c>38EAC</c>,
        /// 7D-16C <c>3F963</c> — 2 đỉnh trùng nhau thành part "not built" và dòng "WEB 374x0.0"). 2 cung tròn khép kín vẫn hợp lệ.</summary>
        public static bool IsDegenerate(int vertices, double area, double length)
            => length <= Rounding || (vertices < 3 && area <= Rounding);
    }
}
