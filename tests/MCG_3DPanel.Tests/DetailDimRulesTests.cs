using System.Collections.Generic;
using System.Linq;
using MCG_3DPanel.Services.Detail;
using Xunit;

namespace MCG_3DPanel.Tests
{
    /// <summary>Kích thước tự động, theo cách đặt trên 5 bản tay (2026-12-22).</summary>
    public class DetailDimRulesTests
    {
        static List<P2> Box(double x0, double y0, double x1, double y1) =>
            new List<P2> { new P2(x0, y0), new P2(x1, y0), new P2(x1, y1), new P2(x0, y1) };

        static AnnPart Cut(string h, string type, double x0, double y0, double x1, double y1) =>
            new AnnPart { Handle = h, Type = type, Cuts = { Box(x0, y0, x1, y1) } };

        static AnnPart Seen(string h, string type, params double[][] lines) => new AnnPart
        {
            Handle = h, Type = type, Edges = lines.Select(l => new[] { new P2(l[0], l[1]), new P2(l[2], l[3]) }).ToList(),
        };

        // HP cắt cả tiết diện: lưng phẳng (cạnh dài) bên phải, bầu quay ra mép
        static AnnPart Hp(string h, double back, int bulb) => new AnnPart
        {
            Handle = h, Type = "HP",
            Cuts = { new List<P2> { new P2(back, 0), new P2(back, -120), new P2(back + bulb * 22, -120), new P2(back + bulb * 22, -110),
                                    new P2(back + bulb * 6, -90), new P2(back + bulb * 6, 0) } },
        };

        static AnnInput Sec(double left, double right, params AnnPart[] parts) =>
            new AnnInput { Section = true, Left = left, Right = right, Parts = parts.ToList() };

        static string Values(IEnumerable<AnnDim> d) => string.Join(" | ", d.Select(x => (x.Reference ? "(" : "") + x.Value.ToString("0") + (x.Reference ? ")" : "")));

        // 16S 1B-1B: 60 | 480 | 300
        static AnnInput Typical(params AnnPart[] more) => Sec(-800, 737, new[]
        {
            Cut("t", "TopPlate", -737, 0, 737, 6), Hp("hp", -677, -1), Cut("w", "Web", -217, -374, -197, 0),
            Seen("e", "Web", new double[] { 102, -374, 102, 0 }),
        }.Concat(more).ToArray());

        [Fact]
        public void Section_chain_runs_deck_edge_to_HP_back_to_web_to_plate_end()
            => Assert.Equal("60 | 480 | 299", Values(DetailDimRules.For(Typical())));

        // 17P 1C-1C: 157 tới mặt xa Closing Plate nhìn thấy, rồi 1 số tới đầu bản bụng
        [Fact]
        public void Edge_without_cut_plate_measures_to_the_visible_closing_plate_then_the_far_web_end()
            => Assert.Equal("157 | 1115", Values(DetailDimRules.For(Sec(-800, 745, Cut("t", "TopPlate", -745, 0, 745, 6),
                Seen("c", "ClosedPlate", new double[] { -608, -374, -608, 0 }, new double[] { -588, -374, -588, 0 }),
                Seen("w1", "Web", new double[] { -73, -374, -73, 0 }), Seen("w2", "Web", new double[] { 527, -374, 527, 0 })))));

        // 16S 3A-3A / 17P 3B-3B: mép lỗ boong → đầu FB nằm dọc hình; FB nhìn từ cạnh nằm sau không tính
        [Fact]
        public void Deck_opening_edge_to_the_end_of_the_flat_bar_beside_it()
            => Assert.Equal("73", Values(DetailDimRules.For(Sec(-700, 700, Cut("t", "TopPlate", -700, 0, -70, 6),
                Seen("f", "FlatBar", new double[] { -424, -120, -424, 0 }, new double[] { -143, -120, -143, 0 }),
                Seen("g", "FlatBar", new double[] { -120, -120, -120, 0 }, new double[] { -114, -120, -114, 0 })))));

        // 16C 4B-4B: HP không bị cắt nhưng nhìn thấy đầu ⇒ vẫn 60 | 480 | 350
        [Fact]
        public void Visible_HP_starts_the_chain_like_a_cut_one()
            => Assert.Equal("60 | 480 | 350", Values(DetailDimRules.For(Sec(-894, 924, Cut("t", "TopPlate", -893.5, 0, 893.5, 6),
                Seen("hp", "HP", new double[] { 833.5, -120, 833.5, 0 }, new double[] { 839.5, -90, 839.5, 0 }, new double[] { 833.5, -120, 853, -120 }),
                Cut("w", "Web", 353.5, -374, 363.5, 0), Seen("e", "Web", new double[] { 3.5, -374, 3.5, 0 })))));

        [Fact]
        public void Section_between_two_break_lines_measures_HP_to_web()
        {
            var i = Sec(-700, 700, Cut("t", "TopPlate", -700, 0, 700, 6), Hp("hp", -20, -1), Cut("w", "Web", 440, -374, 450, 0));
            Assert.Equal("470", Values(DetailDimRules.For(i)));
        }

        // Bản tay 16P / 16S / 17P / 16C: đầu HP chạy quá lưng HP vuông góc 21 (phía bầu) / 15
        [Theory]
        [InlineData(21, 1)]
        [InlineData(15, 1)]
        public void Plan_measures_HP_end_past_the_back_of_the_crossing_HP(double past, int count)
        {
            var i = new AnnInput
            {
                Region = DetailRegion.FromPolyline(new[] { (-1000.0, -1000.0, 0.0), (1000.0, -1000.0, 0.0), (1000.0, 1000.0, 0.0), (-1000.0, 1000.0, 0.0) }, true, out _),
                Parts =
                {
                    Cut("a", "HP", 0, -500, 6, 0),
                    new AnnPart { Handle = "b", Type = "HP", Cuts = { Box(6, -past, 500, -past + 6) },
                        Edges = { new[] { new P2(6, -past + 22), new P2(500, -past + 22) } } },
                },
            };
            var d = DetailDimRules.For(i).Where(x => x.Vertical).ToList();
            Assert.Equal(count, d.Count);
            Assert.Equal(past, d[0].Value, 1);
        }

        [Fact]
        public void Section_chain_skips_brackets_flat_bars_and_closing_plates_in_between()
            => Assert.Equal("60 | 480 | 299", Values(DetailDimRules.For(Typical(
                Cut("b", "Bracket", -500, -374, -490, 0), Cut("f", "FlatBar", -400, -80, -394, 0), Cut("c", "ClosedPlate", -300, -374, -294, 0)))));

        [Fact]
        public void Deck_plate_cut_by_the_view_border_gives_no_edge_dimension()
        {
            var i = Typical();
            i.Left = -737;   // hộp cắt đi ngang tấm boong đúng chỗ này
            Assert.DoesNotContain(DetailDimRules.For(i), d => d.Key.Contains(DetailDimRules.TopKey));
        }

        [Fact]
        public void Section_seen_from_the_other_side_gives_the_same_values()
        {
            var i = Sec(-737, 800, Cut("t", "TopPlate", -737, 0, 737, 6), Hp("hp", 677, 1), Cut("w", "Web", 197, -374, 217, 0),
                Seen("e", "Web", new double[] { -102, -374, -102, 0 }));
            Assert.Equal("60 | 480 | 299", Values(DetailDimRules.For(i)));
        }

        [Fact]
        public void Bevelled_plate_end_is_measured_once_to_the_far_line()
            => Assert.Equal("60 | 480 | 315", Values(DetailDimRules.For(Typical(Seen("e2", "Web", new double[] { 118, -374, 118, 0 })))));

        [Fact]
        public void A_value_already_on_the_plan_is_in_brackets_whatever_its_direction()
            => Assert.Equal("(60) | 480 | 299", Values(DetailDimRules.For(Typical(), new[] { "V|TOP|hp~2" })));

        [Fact]
        public void A_chain_whose_texts_fit_stays_on_one_line()   // 17P 3A-3A: (157) | 1650 | 400
        {
            var i = Sec(-2000, 2500, Cut("t", "TopPlate", -1000, 0, 2500, 6), Cut("w", "Web", -863, -374, -843, 0),
                Seen("a", "Web", new double[] { 807, -374, 807, 0 }), Seen("b", "Web", new double[] { 1207, -374, 1207, 0 }));
            var d = DetailDimRules.For(i, new[] { "V|TOP|w" });
            Assert.Equal("(157) | 1650 | 400", Values(d));
            Assert.Single(d.Select(x => x.LineAt).Distinct());
        }

        [Fact]
        public void A_text_too_wide_for_its_dimension_does_not_land_on_the_next_one()   // AutoCAD đẩy chữ sang bên phải
        {
            var d = DetailDimRules.For(Typical(), new[] { "V|TOP|hp" });
            Assert.NotEqual(d[0].LineAt, d[1].LineAt);
        }

        [Fact]
        public void Section_without_plates_gives_nothing() => Assert.Empty(DetailDimRules.For(Sec(0, 100)));

        static AnnInput PlanOf(List<P2> top, params AnnPart[] parts) => new AnnInput
        {
            Region = new DetailRegion { Corners = Box(0, 0, 2000, 1000).ToArray() }, Top = { top }, Parts = parts.ToList(),
        };

        static AnnPart HpPlan(string h, double x, double y0, double y1)
        {
            var p = Cut(h, "HP", x, y0, x + 6, y1);           // bụng 6 mm, bầu nhìn thấy phía x nhỏ ⇒ lưng = x + 6
            p.Edges.Add(new[] { new P2(x - 16, y0), new P2(x - 16, y1) });
            return p;
        }

        [Fact]
        public void Plan_measures_the_deck_edge_to_the_back_of_the_HP()
            => Assert.Equal("60", Values(DetailDimRules.For(PlanOf(Box(100, 0, 2000, 1000), HpPlan("hp", 154, 0, 1000)))));

        [Fact]
        public void Plan_ignores_the_border_of_the_view()
            => Assert.Empty(DetailDimRules.For(PlanOf(Box(0, 0, 2000, 1000), HpPlan("hp", 54, 0, 1000))));

        [Fact]
        public void Plan_ignores_an_HP_far_from_the_edge()
            => Assert.Empty(DetailDimRules.For(PlanOf(Box(100, 0, 2000, 1000), HpPlan("hp", 394, 0, 1000))));

        [Fact]
        public void Plan_does_not_measure_a_skewed_plate()
        {
            var skew = new AnnPart { Handle = "s", Type = "FlatBar", Cuts = { new List<P2> { new P2(130, 0), new P2(136, 0), new P2(336, 1000), new P2(330, 1000) } } };
            Assert.Empty(DetailDimRules.For(PlanOf(Box(100, 0, 2000, 1000), skew)));
        }

        [Fact]
        public void Plan_dimension_lines_are_outside_the_view_and_do_not_overlap()
        {
            var d = DetailDimRules.For(PlanOf(Box(100, 0, 2000, 1000), HpPlan("hp", 154, 0, 1000), Cut("f", "FlatBar", 160, 600, 166, 1000),
                Cut("c", "ClosedPlate", 240, 0, 250, 1000)));
            Assert.Equal(3, d.Count);
            Assert.All(d, x => Assert.True(x.LineAt < 0 || x.LineAt > 1000));
            Assert.Equal(d.Count, d.Select(x => x.LineAt).Distinct().Count());
        }

        [Fact]
        public void On_an_enlarged_view_the_dimension_lines_keep_their_distance_on_paper()
        {
            var i = PlanOf(Box(100, 0, 2000, 1000), HpPlan("hp", 154, 0, 1000));
            double one = DetailDimRules.For(i)[0].LineAt;
            i.Scale = 5;
            double five = DetailDimRules.For(i)[0].LineAt;
            Assert.Equal(one > 1000 ? one - 1000 : -one, 5 * (five > 1000 ? five - 1000 : -five), 6);
        }

        static string At(P2 p) => $"{p.X:0},{p.Y:0}";

        // Bản tay: 93% điểm đo của Section, 86% của Plan / View bắt đúng góc tấm (đo 2026-12-23)
        [Fact]
        public void Section_points_sit_on_the_corners_of_the_measured_plates()
            => Assert.Equal("-737,6 -677,0 | -677,0 -197,0 | -197,0 102,0",
                string.Join(" | ", DetailDimRules.For(Typical()).Select(x => At(x.A) + " " + At(x.B))));

        // 17P 3A-3A: phần trên của đầu bản bụng khuất sau FB ⇒ không bắt vào góc khuất, bắt đầu nét đứng nhìn thấy
        [Fact]
        public void Web_end_partly_hidden_is_measured_at_the_visible_end_of_its_line()
        {
            var i = Sec(-800, 737, Cut("t", "TopPlate", -737, 0, 737, 6), Hp("hp", -677, -1), Cut("w", "Web", -217, -374, -197, 0),
                Seen("e", "Web", new double[] { 102, -374, 102, -120 }, new double[] { -197, 0, 102, 0 }));
            Assert.Equal("102,-120", At(DetailDimRules.For(i).Last().B));
        }

        [Fact]
        public void Plan_points_sit_on_the_corners_nearest_the_dimension_line()
        {
            var low = DetailDimRules.For(PlanOf(Box(100, 0, 2000, 1000), HpPlan("hp", 154, 50, 400)))[0];
            Assert.True(low.LineAt < 0);
            Assert.Equal("100,0 160,50", At(low.A) + " " + At(low.B));
            var high = DetailDimRules.For(PlanOf(Box(100, 0, 2000, 1000), HpPlan("hp", 154, 600, 950)))[0];
            Assert.True(high.LineAt > 1000);
            Assert.Equal("100,1000 160,950", At(high.A) + " " + At(high.B));
        }

        [Fact]
        public void Keys_are_unique()
        {
            var d = DetailDimRules.For(PlanOf(new List<P2> { new P2(100, 0), new P2(2000, 0), new P2(2000, 1000), new P2(120, 1000), new P2(120, 500), new P2(100, 500) },
                HpPlan("hp", 154, 0, 1000)));
            Assert.Equal(2, d.Count);
            Assert.Equal(2, d.Select(x => x.Key).Distinct().Count());
        }
    }
}
