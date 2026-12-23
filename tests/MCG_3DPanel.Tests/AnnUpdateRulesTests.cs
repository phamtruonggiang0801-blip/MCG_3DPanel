using System.Collections.Generic;
using System.Linq;
using MCG_3DPanel.Services.Detail;
using Xunit;

namespace MCG_3DPanel.Tests
{
    /// <summary>Update Details với kích thước / ghi chú tự động: chỉ đụng phần tool tạo (kỹ sư duyệt 2026-12-22).</summary>
    public class AnnUpdateRulesTests
    {
        static string Run(string[] known, (string key, bool moved)[] live, params string[] wanted) =>
            string.Join(" ", AnnUpdateRules.Plan(known, live, wanted).Select(s => s.Action + ":" + s.Key));

        [Fact]
        public void An_untouched_item_is_redrawn_in_place()
            => Assert.Equal("Refresh:a", Run(new[] { "a" }, new[] { ("a", false) }, "a"));

        [Fact]
        public void An_item_the_user_dragged_keeps_its_position()
            => Assert.Equal("KeepPlace:a", Run(new[] { "a" }, new[] { ("a", true) }, "a"));

        [Fact]
        public void An_item_the_user_erased_does_not_come_back()
            => Assert.Equal("", Run(new[] { "a" }, new (string, bool)[0], "a"));

        [Fact]
        public void A_new_item_is_added()
            => Assert.Equal("Refresh:a Add:b", Run(new[] { "a" }, new[] { ("a", false) }, "a", "b"));

        [Fact]
        public void An_item_whose_plate_is_gone_is_erased_even_when_dragged()
            => Assert.Equal("Erase:a", Run(new[] { "a" }, new[] { ("a", true) }));

        [Fact]
        public void A_detail_drawn_before_this_feature_gets_nothing()
            => Assert.Equal("", Run(null, new (string, bool)[0], "a", "b"));

        [Fact]
        public void The_known_list_remembers_erased_items_for_the_next_update()
            => Assert.Equal(new[] { "a", "b", "c" }, AnnUpdateRules.Known(new[] { "a", "b" }, new[] { "b", "c" }));

        // Ghi chú cũ = leader "/L" + chữ "/T"; nay là 1 Leader Note mang khoá gốc
        [Fact]
        public void An_old_two_piece_note_is_replaced_by_one_leader_note()
        {
            var plan = AnnUpdateRules.Plan(new[] { "N|A/L", "N|A/T" }, new[] { ("N|A/L", false), ("N|A/T", true) }, new[] { "N|A" });
            Assert.Equal(new[] { (AnnAction.Add, "N|A"), (AnnAction.Erase, "N|A/L"), (AnnAction.Erase, "N|A/T") }, plan);
        }

        [Fact]
        public void An_old_two_piece_note_the_user_erased_does_not_come_back()
        {
            Assert.Empty(AnnUpdateRules.Plan(new[] { "N|A/L", "N|A/T" }, new (string, bool)[0], new[] { "N|A" }));
        }

        [Fact]
        public void An_old_note_with_one_piece_left_is_still_replaced()
        {
            var plan = AnnUpdateRules.Plan(new[] { "N|A/L", "N|A/T" }, new[] { ("N|A/T", false) }, new[] { "N|A" });
            Assert.Equal(new[] { (AnnAction.Add, "N|A"), (AnnAction.Erase, "N|A/T") }, plan);
        }
    }
}
