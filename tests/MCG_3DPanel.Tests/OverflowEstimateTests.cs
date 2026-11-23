using System;
using MCG_3DPanel.Services.PlanView;
using Xunit;

namespace MCG_3DPanel.Tests
{
    /// <summary>Ước lượng tràn khung theo hộp chữ thật (lỗi 2026-11-23, 7D-17P bộ Gọn 1:50: báo 8 mm, hộp bao thật lấn 12.4 mm).
    /// Kỹ sư chốt: giữ cách đặt chữ theo tờ tay, chỉ cảnh báo đúng số mm + phía để tự dời.</summary>
    public class OverflowEstimateTests
    {
        private const int Sc = 50;
        private static readonly SheetContext S = new SheetContext { Scale = Sc, FrameX = 0, FrameY = 0, AssyTransform = new[] { 1.0, 0, 0, 1, 0, 0 } };

        /// <summary>Chuỗi dọc bên trái mặt cắt Y-Y: điểm đo x 1990.7, đường kích thước x 895.7 (17.9 mm giấy; khung trong x 16).</summary>
        private static PvDim Left(double y1, double y2) => new PvDim
        {
            Space = PvSpace.Sheet, X1 = 1990.7, Y1 = y1, X2 = 1990.7, Y2 = y2, LineX = 895.7, LineY = y2, Rotation = Math.PI / 2,
        };

        private static PlanViewModel Model(params PvDim[] ds) { var m = new PlanViewModel(); m.Dims.AddRange(ds); return m; }

        [Fact] public void MovedText_CountsLandingOffsetAndTextHeight()
        {
            // Chữ 209.9 đặt tại x 380 (7.6 mm); DIMTMOVE 1 ⇒ AutoCAD vẽ chữ phía "trên" landing 2.5 mm (−x) ⇒ mép 7.6 − 2.5 − 1.5 = 3.6
            // ⇒ tràn 12.4 = đúng hộp bao đo trong AutoCAD (ước lượng cũ chỉ lấy điểm đặt: 8.4).
            var d = Left(9147.0, 8937.2); d.TextX = 380; d.TextY = 9042;
            Assert.Equal(12.4, PlanViewBuilder.Overflow(Model(d), S), 6);
        }

        [Fact] public void DefaultText_OnOutsideOfLeftChain()
        {
            // Chữ 2045 AutoCAD tự đặt: phía "trên" của kích thước xoay 90° là −x ⇒ mép ngoài 17.914 − 2.5 − 1.5 (đo thật: x 696 ⇒ 2.09).
            Assert.Equal(16 - (895.7 / Sc - 4), PlanViewBuilder.Overflow(Model(Left(9147.0, 11192.0)), S), 6);
        }

        [Fact] public void DefaultText_OnInsideOfRightChain_NotCounted()
        {
            // Chuỗi dọc bên phải sát khung (đường 815 mm, khung 816): chữ phía "trên" = −x = vào trong ⇒ không tràn
            // (ước lượng cũ ±5 mm hai phía báo tràn 4 mm).
            var d = new PvDim { Space = PvSpace.Sheet, X1 = 39000, Y1 = 9147, X2 = 39000, Y2 = 11192, LineX = 815 * Sc, LineY = 11192, Rotation = Math.PI / 2 };
            Assert.True(PlanViewBuilder.Overflow(Model(d), S) <= 0);
        }

        [Fact] public void ReportsSide()
        {
            var d = Left(9147.0, 8937.2); d.TextX = 380; d.TextY = 9042;
            var (mm, side) = PlanViewBuilder.OverflowAt(Model(d), S);
            Assert.Equal(12.4, mm, 6);
            Assert.Equal("left", side);
        }

        [Fact] public void Warning_SaysHowFarAndWhichWay()
        {
            string w = PlanViewModel.OverflowWarning(12.4, "left", Sc);
            Assert.Contains("12.4 mm past the left edge", w);
            Assert.Contains("move the plan view 13 mm (650 in model) right", w);
            Assert.Equal("", PlanViewModel.OverflowWarning(0, null, Sc));
            Assert.Contains("down", PlanViewModel.OverflowWarning(2, "top", Sc));
        }
    }
}
