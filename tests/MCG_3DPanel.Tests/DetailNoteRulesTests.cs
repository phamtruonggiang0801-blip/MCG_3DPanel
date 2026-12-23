using System.Collections.Generic;
using System.Linq;
using MCG_3DPanel.Services.Detail;
using Xunit;

namespace MCG_3DPanel.Tests
{
    /// <summary>Ghi chú tấm tự động, chữ như trên 5 bản tay (2026-12-22).</summary>
    public class DetailNoteRulesTests
    {
        static AnnPart Part(string h, string type, double x, double y, double len, string code = "", double l = 0, double w = 0, double ht = 0) => new AnnPart
        {
            Handle = h, Type = type, Code = code, Length = l, Width = w, Height = ht,
            Cuts = { new List<P2> { new P2(x, y), new P2(x + 10, y), new P2(x + 10, y + len), new P2(x, y + len) } },
        };

        static List<AnnNote> For(bool section, params AnnPart[] parts) =>
            DetailNoteRules.For(new AnnInput { Section = section, Parts = parts.ToList() }, new List<AnnDim>());

        static string[] Texts(bool section, params AnnPart[] parts) => For(section, parts).Select(n => n.Text).OrderBy(t => t).ToArray();

        [Fact]
        public void Texts_follow_the_hand_drawings()
            => Assert.Equal(new[] { "BKT. 'OB1'", "CLOSING PLATE\n457x374x10.0", "FACE PLATE", "FB 80x6" }, Texts(false,
                Part("a", "Bracket", 0, 0, 300, code: "OB1"), Part("b", "ClosedPlate", 100, 0, 457, l: 457.2, w: 10, ht: 374),
                Part("c", "FacePlate", 200, 0, 800), Part("d", "FlatBar", 300, 0, 400, l: 400, w: 6, ht: 80)));

        [Fact]
        public void One_note_per_kind_of_plate()
            => Assert.Equal(new[] { "BKT. 'OB'", "BKT. 'OB1'" }, Texts(false,
                Part("a", "Bracket", 0, 0, 300, code: "OB1"), Part("b", "Bracket", 100, 0, 300, code: "OB1"), Part("c", "Bracket", 200, 0, 300, code: "OB")));

        [Fact]
        public void A_section_notes_only_brackets()
            => Assert.Equal(new[] { "BKT. 'BF'" }, Texts(true, Part("a", "Bracket", 0, 0, 300, code: "BF"), Part("c", "FacePlate", 200, 0, 800),
                Part("b", "ClosedPlate", 100, 0, 457, l: 457, w: 10, ht: 374), Part("d", "FlatBar", 300, 0, 400, l: 400, w: 6, ht: 80)));

        [Fact]
        public void A_bracket_without_a_code_gets_no_note() => Assert.Empty(Texts(false, Part("a", "Bracket", 0, 0, 300)));

        [Fact]
        public void The_leader_points_at_the_largest_plate_of_the_kind()
        {
            var n = Assert.Single(For(false, Part("a", "Bracket", 0, 0, 100, code: "OB"), Part("b", "Bracket", 500, 0, 300, code: "OB")));
            Assert.InRange(n.Head.X, 500, 510);
            Assert.Equal(150, n.Head.Y, 3);
        }

        [Fact]
        public void Notes_stand_outside_the_view_and_the_dimensions_without_overlap()
        {
            var parts = Enumerable.Range(0, 5).Select(k => Part("p" + k, "Bracket", k * 5, 100, 300, code: "OB" + k)).ToList();
            var dims = new List<AnnDim> { new AnnDim { Vertical = true, LineAt = -180 } };
            var notes = DetailNoteRules.For(new AnnInput { Parts = parts }, dims);
            Assert.Equal(5, notes.Count);
            Assert.All(notes, n => Assert.True(n.Left ? n.Elbow.X < -180 : n.Elbow.X > 30));
            foreach (var side in notes.GroupBy(n => n.Left))
            {
                var ys = side.Select(n => n.Elbow.Y).OrderBy(y => y).ToList();
                for (int i = 1; i < ys.Count; i++) Assert.True(ys[i] - ys[i - 1] >= 60);
            }
        }

        [Fact]
        public void Plan_notes_stay_clear_of_the_section_marks_beside_the_view()
        {
            var parts = new[] { Part("a", "Bracket", 0, 0, 300, code: "OB"), Part("b", "Bracket", 500, 0, 300, code: "OB1") };
            Assert.All(For(false, parts), n => Assert.True(n.Left ? n.Elbow.X <= -360 : n.Elbow.X >= 510 + 360));
            Assert.All(For(true, parts), n => Assert.True(n.Left ? n.Elbow.X > -360 : n.Elbow.X < 510 + 360));   // section không có ký hiệu
        }

        [Fact]
        public void The_leader_prefers_a_plate_that_is_cut_over_one_seen_behind()
        {
            var seen = new AnnPart { Handle = "s", Type = "Bracket", Code = "OB", Edges = { new[] { new P2(900, 0), new P2(900, 800) } } };
            Assert.InRange(Assert.Single(For(true, seen, Part("a", "Bracket", 0, 0, 100, code: "OB"))).Head.X, 0, 10);
        }

        [Fact]
        public void Text_with_an_unreadable_size_is_not_invented()
            => Assert.Equal(new[] { "CLOSING PLATE" }, Texts(false, Part("b", "ClosedPlate", 100, 0, 457), Part("f", "FlatBar", 0, 0, 90)));
    }
}
