using System;
using System.Collections.Generic;
using System.Linq;
using MCG_3DPanel.Services.PlanView;
using Xunit;

namespace MCG_3DPanel.Tests
{
    /// <summary>Chiều dài Top Plate trên mặt cắt theo 5 quy tắc kỹ sư duyệt 2026-12-23: vẽ mọi thanh còn trong tab Naming; thanh ngoài
    /// cạnh chính ⇒ kéo tấm ra mép thật gần nhất; girder có bản cánh ⇒ cạnh dài nhất phía ngoài; đường chéo không theo tai; có báo.
    /// Đường bao thật của 5 panel (dump 2026-12-22), chiều dài tay từ CAS-0062239 / 62241 / 62242 / 67067 / 68762.</summary>
    public class SectionPlateExtentTests
    {
        private static readonly List<(double, double)> O16P = new List<(double, double)>
        {
            (12770, 3922.34), (12409.56, 3922.34), (12379.56, 3892.34), (12379.56, 3714.7), (12338.78, 3714.7), (12279.73, 3740.32), (11928.66, 3740.32),
            (11869.66, 3714.7), (10554.66, 3714.7), (10554.66, 3539.38), (10536.66, 3511.89), (2493.05, 0.05), (571.93, -0.07), (571.99, 109.88),
            (541.99, 139.9), (352.0, 139.9), (322.0, 109.9), (322.0, 0), (0, 0), (0, 12891.35), (264.44, 12891.35),
            (294.44, 12921.35), (294.44, 13392.34), (829.55, 13392.36), (829.55, 12979.95), (859.55, 12949.95), (11494.46, 12949.93), (11524.46, 12979.93),
            (11524.46, 13352.98), (12474.46, 13352.98), (12474.46, 12921.35), (12504.46, 12891.35), (12770, 12891.36),
        };

        private static readonly List<(double, double)> O16S = new List<(double, double)>
        {
            (10068.65, 11850.2), (10068.65, 11740.08), (10098.65, 11710.08), (10288.65, 11710.08), (10318.65, 11740.08), (10318.65, 11850.21), (10823.38, 11850.24),
            (10823.38, -66.1), (10428.35, -65.71), (10398.35, -95.71), (10398.35, -418.87), (9895.55, -418.87), (9895.55, -74.88), (9865.55, -44.88),
            (9429.41, -44.88), (9389.4, -54.89), (6569.42, -54.89), (6529.41, -44.88), (6229.41, -44.88), (6189.4, -54.89), (4016.12, -54.89),
            (3985.36, -84.88), (3985.36, -469.07), (3495.36, -469.07), (3495.36, -33.88), (3465.36, -3.88), (3358.36, -3.88), (3358.36, 1885.12),
            (3328.36, 1915.12), (3188.35, 1915.12), (3188.35, 11849.87), (3510.36, 11849.89), (3510.36, 11739.72), (3540.36, 11709.72), (3730.36, 11709.72),
            (3760.36, 11739.72), (3760.36, 11849.9),
        };

        private static readonly List<(double, double)> O16C = new List<(double, double)>
        {
            (11870.11, 14237.36), (11929.11, 14262.98), (12280.18, 14262.98), (12339.23, 14237.36), (12380.01, 14237.36), (12380.01, 13925.0), (12480.01, 13825.0),
            (12770.0, 13825.0), (12770.0, 215.0), (12626.0, 215.0), (12626.0, 362.26), (12596.0, 392.26), (12410.01, 392.25), (12380.01, 362.25),
            (12380.01, -0.02), (572.0, 0), (572.0, 109.9), (542.0, 139.9), (352.0, 139.9), (322.0, 109.9), (322.0, 0),
            (0.0, -0.01), (0.0, 10522.43), (322.45, 10522.43), (322.45, 10412.28), (352.45, 10382.28), (542.45, 10382.28), (572.45, 10412.28),
            (572.45, 10522.43), (2500, 10522.74), (10567.11, 14044.83), (10585.11, 14072.33), (10585.11, 14237.36),
        };

        private static readonly List<(double, double)> O17P = new List<(double, double)>
        {
            (-359.04, -12891.26), (15367.96, -12891.51), (15367.96, -12781.46), (15397.96, -12751.46), (15587.96, -12751.46), (15617.96, -12781.46), (15617.96, -12891.51),
            (15939.77, -12891.52), (15939.86, -0.0), (15674.78, -0.0), (15644.78, 30.0), (15644.88, 500.79), (14622.58, 500.79), (14622.58, 91.0),
            (14592.58, 61.0), (829.96, 61.0), (799.96, 91.0), (799.96, 464.93), (264.85, 464.93), (264.85, 29.87), (234.85, -0.13),
            (0, -0.13), (-0.18, -12270.34), (-30.18, -12300.34), (-359.03, -12300.34),
        };

        private static PlanViewInput Panel(string p)
        {
            var o = p == "16P" ? O16P : p == "16S" ? O16S : p == "16C" ? O16C : p == "17P" ? O17P : PlanView7D17CTests.Outline;
            var i = new PlanViewInput { Panel = "7D-" + p, PlateThickness = 6, HasLashingHoleBlock = true,
                                        TopPlate = (o.Min(q => q.Item1), o.Min(q => q.Item2), o.Max(q => q.Item1), o.Max(q => q.Item2)) };
            i.PlateOutline.AddRange(o);
            return i;
        }

        private static SheetContext Sheet(PlanViewInput i) => new SheetContext
        {
            Scale = 50, PlanMinX = i.TopPlate.MinX, PlanMinY = i.TopPlate.MinY, PlanMaxX = i.TopPlate.MaxX, PlanMaxY = i.TopPlate.MaxY,
            AssyTransform = new[] { 1.0, 0, 0, 1, 0, 0 },
        };

        /// <summary>Thanh chạy vuông góc mặt cắt <paramref name="which"/>, tâm tại <paramref name="at"/> (hệ block).</summary>
        private static void Add(PlanViewInput i, char which, string kind, double at, string name, double t = 6, bool flange = false)
        {
            int line = i.Members.Count + 1;
            PvMember M(string k, double th, double h) => new PvMember
            {
                Line = line, Name = name, Kind = k, Dir = which == 'X' ? "T" : "L", Thickness = th, Height = h,
                X0 = which == 'X' ? at : 1000, X1 = which == 'X' ? at : 1400, Y0 = which == 'X' ? 1000 : at, Y1 = which == 'X' ? 1400 : at,
                ProfileBlock = k == "HP" ? "HP120x6" : k == "FB" ? "BS 120x6" : null,
            };
            i.Members.Add(M(kind, t, kind == "Web" ? 374 : 120));
            if (flange) i.Members.Add(M("Flange", 150, 20));
        }

        private static double Length(PvSection s) => s.Plates[0].X1 - s.Plates[0].X0;

        [Theory]
        [InlineData("16P", 'X', 12770.0)] [InlineData("16P", 'Y', 12950.0)]
        [InlineData("16S", 'X', 7635.0)] [InlineData("16S", 'Y', 11905.1)]   // X-X tay 7705: lệch chính đường bao của tờ tay
        [InlineData("17P", 'X', 15939.9)] [InlineData("17P", 'Y', 12952.5)]
        [InlineData("16C", 'X', 12770.0)]
        [InlineData("17C", 'X', 15925.0)] [InlineData("17C", 'Y', 22465.5)]
        public void NoMemberOutside_PlateIsMainEdgeLength(string p, char which, double expected)
        {
            var i = Panel(p);
            Assert.Equal(expected, Length(SectionRules.Build(i, which, Sheet(i))), 0.1);
        }

        [Theory]
        [InlineData("16P", 'Y', 13313.4, 0.0, 13353.0)]
        [InlineData("16S", 'Y', -431.7, -469.07, 12319.3)]
        [InlineData("17P", 'X', -322.0, -359.04, 16298.9)]
        [InlineData("17P", 'Y', 441.0, -12891.52, 13356.4)]
        [InlineData("17C", 'X', -372.0, -444.93, 16385.3)]
        [InlineData("17C", 'Y', -22834.7, -22871.61, 22871.6)]
        public void MemberOnTab_ExtendsPlateToNearestRealEdge(string p, char which, double at, double start, double expected)
        {
            var i = Panel(p);
            Add(i, which, "FB", at, "BS");
            var s = SectionRules.Build(i, which, Sheet(i));
            Assert.Equal(expected, Length(s), 0.1);
            Assert.Equal(start, which == 'X' ? s.X : s.Y, 0.1);            // block dời theo đầu tấm mới
            var profile = Assert.Single(s.Profiles);                       // thanh vẫn được vẽ, nằm trong tấm
            Assert.InRange(profile.X, 0, Length(s));
            Assert.Equal(at - 3, profile.X + (which == 'X' ? s.X : s.Y), 0.1);
        }

        [Fact] public void FlangedGirders_ExtendPlateToLongestEdgeOutside_16C()
        {
            var i = Panel("16C");
            Add(i, 'Y', "Web", 12497, "L3", flange: true); Add(i, 'Y', "Web", 13768, "L4", flange: true);
            var s = SectionRules.Build(i, 'Y', Sheet(i));
            Assert.Equal(14237.4, Length(s), 0.1);                         // tờ tay 14237.3
            Assert.Equal("", s.ExtensionNote);                             // đây là cạnh chính của tấm, không phải tai
        }

        [Fact] public void FlangedGirderThenStiffeners_StayOnGirderEdge_16C()
        {
            var i = Panel("16C");
            Add(i, 'Y', "Web", 13768, "L4", flange: true); Add(i, 'Y', "HP", 14180.4, "HL19");
            var s = SectionRules.Build(i, 'Y', Sheet(i));
            Assert.Equal(14237.4, Length(s), 0.1);
            Assert.Contains(s.Dims, d => Math.Abs(Math.Abs(d.Y2 - d.Y1) - 60) < 0.1);   // tờ tay: 60 ở đầu trên
        }

        [Fact] public void EndDimension_FromMemberOnTabToPlateEnd_16P()
        {
            var i = Panel("16P");
            Add(i, 'Y', "HP", 63, "HL1"); Add(i, 'Y', "FB", 13313.4, "BS");
            var s = SectionRules.Build(i, 'Y', Sheet(i));
            Assert.Contains(s.Dims, d => Math.Abs(Math.Max(d.Y1, d.Y2) - 13353) < 0.1 && Math.Abs(Math.Min(d.Y1, d.Y2) - 13310.4) < 0.1);
        }

        [Fact] public void DeletedMemberOnTab_DoesNotExtend()
        {
            var i = Panel("16P");
            Add(i, 'Y', "FB", 13313.4, "BS"); i.Members[0].Deleted = true;
            Assert.Equal(12950.0, Length(SectionRules.Build(i, 'Y', Sheet(i))), 0.1);
        }

        private static (double Lo, double Hi) DiagonalY(PlanViewInput i)
        {
            var (lines, _) = SheetItemRules.Diagonals(i, Sheet(i));
            var (_, iy) = SheetItemRules.LashingInsertion(i, Sheet(i));
            var ys = lines.SelectMany(l => new[] { l.Y1 - iy, l.Y2 - iy }).ToList();
            return (ys.Min(), ys.Max());
        }

        [Fact] public void Diagonals_IgnoreTabMembers_16P()
        {
            var i = Panel("16P");
            Add(i, 'Y', "FB", 13313.4, "BS");
            Assert.Equal(12949.95, DiagonalY(i).Hi, 0.1);
        }

        [Fact] public void Diagonals_FollowFlangedGirder_16C()
        {
            var i = Panel("16C");
            Add(i, 'Y', "Web", 13768, "L4", flange: true);
            Assert.Equal(14237.36, DiagonalY(i).Hi, 0.1);
        }

        /// <summary>Kích thước bao chiều rộng (đường bao thật). Tờ tay: 16P 13392.3, 17P 13356.2, 17C 22465.5; 16S tay 12269.1 vì đo ở tai
        /// phải, tool đặt bên trái nên đo tới tai trái (đủ bề rộng tấm).</summary>
        [Theory]
        [InlineData("16P", 13392.4, 294.44)]
        [InlineData("16S", 12319.3, 3188.35)]
        [InlineData("17P", 13356.4, 264.85)]          // tờ tay: điểm đo (264.9, 464.9)
        [InlineData("17C", 22465.5, 15940.35)]
        public void OverallWidth_RealOutlines(string p, double expected, double topX)
        {
            var wid = DraftDimRules.Overall(Panel(p), 50).Single(d => d.Rotation != 0);
            Assert.Equal(expected, Math.Abs(wid.Y2 - wid.Y1), 0.1);
            Assert.Equal(topX, wid.Y1 > wid.Y2 ? wid.X1 : wid.X2, 0.1);   // đỉnh thật ở mép trên, gần phía đặt kích thước
        }

        /// <summary>16C: cạnh trên gãy bậc ⇒ cạnh chính theo girder (14237) + gờ 25.6 mm ngay trên nó. Tờ tay 14263.0.</summary>
        [Fact] public void OverallWidth_BrokenTopEdge_16C()
        {
            var i = Panel("16C");
            Add(i, 'Y', "Web", 13768, "L4", flange: true);
            var wid = DraftDimRules.Overall(i, 50).Single(d => d.Rotation != 0);
            Assert.Equal(14263.0, Math.Abs(wid.Y2 - wid.Y1), 0.1);
        }

        /// <summary>16C: lỗ trên cùng của chuỗi dọc (14089.9) nằm trên cạnh dài nhất (10522.6) ⇒ trước đây "(3567.3)" đo ngược xuống. Phải đo
        /// ra mép tấm phía ngoài lỗ (14237.36), điểm đo nằm trên mép thật — có hay không có girder ngoài cạnh đó.</summary>
        [Theory] [InlineData(true)] [InlineData(false)]
        public void LashingReference_NeverMeasuresBackIntoPlate_16C(bool girder)
        {
            var i = Panel("16C");
            if (girder) Add(i, 'Y', "Web", 13768, "L4", flange: true);
            i.Lashing = new PvLashing { Diameter = 55, X = 4120, Y = 8890 };
            foreach (var h in new[] { (4120.0, 8890.0), (4120, 9590), (11520, 13640), (11520, 14089.9), (11055, 14089.9) }) i.Lashing.Holes.Add(h);
            i.Drafts.Add(new PvDraft { Source = "LashingHole", X1 = 4120, Y1 = 8890, X2 = 4120, Y2 = 9590, Rotation = Math.PI / 2 });
            i.Drafts.Add(new PvDraft { Source = "LashingHole", X1 = 11520, Y1 = 14089.9, X2 = 11520, Y2 = 13640, Rotation = Math.PI / 2 });
            var refs = DraftDimRules.Lashing(i, 50, (0, 0)).Where(d => d.TextOverride == "(<>)" && Math.Max(d.Y1, d.Y2) > 14000).ToList();
            var top = Assert.Single(refs);
            Assert.Equal(14089.9, top.Y1, 0.1);
            Assert.Equal(14237.36, top.Y2, 0.1);
            Assert.True(PlateGeometry.OnOutline(i.PlateOutline, top.X2, top.Y2));
        }

        [Fact] public void ExtensionNote_NamesTheMembersAndTheFix()
        {
            var i = Panel("16P");
            Add(i, 'Y', "HP", 13296, "HL18"); Add(i, 'Y', "FB", 13313.4, "BS"); Add(i, 'Y', "FB", 13200, "BS"); Add(i, 'Y', "HP", 5000, "HL7");
            var s = SectionRules.Build(i, 'Y', Sheet(i));
            Assert.Equal(" Section Y-Y extended 403 mm to cover HL18, BS (2). Delete their names in the Naming tab to shorten it.", s.ExtensionNote);
        }

        [Fact] public void ExtensionNote_EmptyWhenNothingOutside()
        {
            var i = Panel("16P");
            Add(i, 'Y', "HP", 5000, "HL7");
            Assert.Equal("", SectionRules.Build(i, 'Y', Sheet(i)).ExtensionNote);
        }
    }
}
