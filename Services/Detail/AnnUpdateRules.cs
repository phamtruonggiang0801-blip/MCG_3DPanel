using System;
using System.Collections.Generic;
using System.Linq;

namespace MCG_3DPanel.Services.Detail
{
    // ⚠️ File THUẦN C# — KHÔNG using Autodesk.*.

    public enum AnnAction { Refresh, KeepPlace, Add, Erase }

    /// <summary>Update Details với kích thước / ghi chú tự động. "Khoá" = tên bền của 1 kích thước / ghi chú trong 1 hình.</summary>
    public static class AnnUpdateRules
    {
        /// <summary><paramref name="known"/> = khoá tool đã từng vẽ cho hình (null ⇒ hình vẽ trước khi có tính năng: không thêm gì);
        /// <paramref name="live"/> = khoá còn trên bản vẽ + người dùng đã kéo đi chưa; <paramref name="wanted"/> = khoá theo 3D hiện tại.
        /// Từng vẽ mà không còn trên bản vẽ ⇒ người dùng đã xoá ⇒ không vẽ lại.</summary>
        public static List<(AnnAction Action, string Key)> Plan(IEnumerable<string> known,
            IEnumerable<(string Key, bool Moved)> live, IEnumerable<string> wanted)
        {
            var res = new List<(AnnAction, string)>();
            if (known == null) return res;
            var old = new HashSet<string>(known, StringComparer.Ordinal);
            var want = (wanted ?? Enumerable.Empty<string>()).ToList();
            var on = new Dictionary<string, bool>(StringComparer.Ordinal);
            foreach (var l in live ?? Enumerable.Empty<(string, bool)>()) on[l.Key] = l.Moved;
            foreach (string k in want)
                if (on.TryGetValue(k, out bool moved)) res.Add((moved ? AnnAction.KeepPlace : AnnAction.Refresh, k));
                else if (!old.Contains(k) && !OldPieces(k).Any(old.Contains)) res.Add((AnnAction.Add, k));
                else if (OldPieces(k).Any(on.ContainsKey)) res.Add((AnnAction.Add, k));   // mảnh cũ còn trên bản vẽ ⇒ thay
            foreach (string k in on.Keys.Except(want)) res.Add((AnnAction.Erase, k));
            return res;
        }

        /// <summary>Ghi chú vẽ trước 2026-12-22 là 2 đối tượng: leader + chữ. Khoá của chúng, theo khoá ghi chú.</summary>
        public static string[] OldPieces(string key) => new[] { key + "/L", key + "/T" };

        /// <summary>Danh sách khoá ghi lại sau Update: giữ cả khoá cũ, để cái đã xoá không quay lại ở lần sau.</summary>
        public static List<string> Known(IEnumerable<string> known, IEnumerable<string> wanted) =>
            (known ?? Enumerable.Empty<string>()).Concat(wanted ?? Enumerable.Empty<string>()).Distinct(StringComparer.Ordinal).ToList();
    }
}
