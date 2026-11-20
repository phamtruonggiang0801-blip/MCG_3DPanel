using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace MCG_3DPanel.Services.Classify
{
    // ⚠️ File THUẦN C# — KHÔNG using Autodesk.* (link sang tests).

    /// <summary>1 part 2D cho việc chọn vai trò block (spec 2026-11-20 block-roles): <see cref="Owner"/> = tên định nghĩa block CHỨA TRỰC
    /// TIẾP part (tầng bất kỳ trong block panel).</summary>
    public sealed class RolePart
    {
        public string Owner { get; set; }
        public string Layer { get; set; }
        public double Area { get; set; }
        public double Length { get; set; }
        public bool Circle { get; set; }
        public double MinX { get; set; }
        public double MinY { get; set; }
        public double MaxX { get; set; }
        public double MaxY { get; set; }
    }

    /// <summary>Vai trò của các block trong 1 panel — tên định nghĩa block. Lưu XRecord MCG3D_ROLES trên định nghĩa block panel.</summary>
    public sealed class RoleSet
    {
        public int Version { get; set; } = 1;
        public string TopPlate { get; set; }
        public string Structure { get; set; }
        /// <summary>null = panel không có block lỗ lashing.</summary>
        public string LashingHole { get; set; }

        public static string ToJson(RoleSet r) => JsonSerializer.Serialize(r ?? new RoleSet());

        /// <summary>JSON hỏng / rỗng ⇒ null.</summary>
        public static RoleSet FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try { return JsonSerializer.Deserialize<RoleSet>(json); }
            catch (JsonException) { return null; }
        }
    }

    public enum Role { TopPlate, Structure, LashingHole }

    /// <summary>1 dòng dropdown vai trò trên tab Input: block + điểm xếp hạng + tóm tắt nội dung (tiếng Anh).</summary>
    public sealed class RoleCandidate
    {
        public string Block { get; set; }
        public double Score { get; set; }
        public string Summary { get; set; }
        public override string ToString() => Block + " — " + Summary;
    }

    /// <summary>Chọn vai trò block theo NỘI DUNG, không theo tên (spec 2026-11-20 block-roles):
    /// Top Plate = block chứa trực tiếp polyline layer "0" diện tích lớn nhất; Structure = block chứa trực tiếp tổng chiều dài AM_0 lớn
    /// nhất; Lashing Hole = block khác 2 block trên chứa nhiều vòng tròn nhất (không có ⇒ null).</summary>
    public static class BlockRoles
    {
        public const string LayerTopPlate = "0";
        public const string LayerStructure = "Mechanical-AM_0";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly StringComparer Cmp = StringComparer.OrdinalIgnoreCase;

        static bool IsPlate(RolePart p) => p.Layer == LayerTopPlate && !p.Circle;
        static bool IsMember(RolePart p) => p.Layer == LayerStructure;

        public static RoleSet AutoPick(IEnumerable<RolePart> parts)
        {
            var list = (parts ?? Enumerable.Empty<RolePart>()).Where(p => !string.IsNullOrEmpty(p.Owner)).ToList();
            string top = list.Where(IsPlate).OrderByDescending(p => p.Area).FirstOrDefault()?.Owner;
            string str = list.Where(IsMember).GroupBy(p => p.Owner, Cmp)
                             .OrderByDescending(g => g.Sum(p => p.Length)).FirstOrDefault()?.Key;
            string lash = list.Where(p => p.Circle && !Cmp.Equals(p.Owner, top) && !Cmp.Equals(p.Owner, str))
                              .GroupBy(p => p.Owner, Cmp).OrderByDescending(g => g.Count()).FirstOrDefault()?.Key;
            return new RoleSet { TopPlate = top, Structure = str, LashingHole = lash };
        }

        /// <summary>Vai trò đã lưu còn khớp block có thật ⇒ dùng; không ⇒ tự chọn lại + <paramref name="note"/>.</summary>
        public static RoleSet Resolve(RoleSet saved, IEnumerable<RolePart> parts, out string note)
        {
            note = null;
            var list = (parts ?? Enumerable.Empty<RolePart>()).ToList();
            if (saved == null) return AutoPick(list);
            var owners = new HashSet<string>(list.Select(p => p.Owner).Where(o => !string.IsNullOrEmpty(o)), Cmp);
            var missing = new[] { saved.TopPlate, saved.Structure }.Where(n => string.IsNullOrEmpty(n) || !owners.Contains(n)).ToList();
            if (!string.IsNullOrEmpty(saved.LashingHole) && !owners.Contains(saved.LashingHole)) missing.Add(saved.LashingHole);
            if (missing.Count == 0) return saved;
            note = $"The saved block roles no longer match ({string.Join(", ", missing.Select(m => string.IsNullOrEmpty(m) ? "empty" : m))} renamed?) — chosen again by content.";
            return AutoPick(list);
        }

        /// <summary>Ứng viên cho 1 vai trò: chỉ block có nội dung đúng vai trò, điểm giảm dần.</summary>
        public static List<RoleCandidate> Candidates(Role role, IEnumerable<RolePart> parts)
        {
            var groups = (parts ?? Enumerable.Empty<RolePart>()).Where(p => !string.IsNullOrEmpty(p.Owner)).GroupBy(p => p.Owner, Cmp);
            var r = new List<RoleCandidate>();
            foreach (var g in groups)
            {
                switch (role)
                {
                    case Role.TopPlate:
                    {
                        var big = g.Where(IsPlate).OrderByDescending(p => p.Area).FirstOrDefault();
                        if (big == null) continue;
                        int holes = g.Count(p => p.Layer == LayerTopPlate) - 1;
                        r.Add(new RoleCandidate
                        {
                            Block = g.Key, Score = big.Area,
                            Summary = $"plate {M(big.MaxX - big.MinX)} × {M(big.MaxY - big.MinY)} m, {holes} holes",
                        });
                        break;
                    }
                    case Role.Structure:
                    {
                        var m = g.Where(IsMember).ToList();
                        if (m.Count == 0) continue;
                        double len = m.Sum(p => p.Length);
                        r.Add(new RoleCandidate { Block = g.Key, Score = len, Summary = $"{m.Count} members, {M(len)} m" });
                        break;
                    }
                    default:
                    {
                        int n = g.Count(p => p.Circle);
                        if (n == 0) continue;
                        r.Add(new RoleCandidate { Block = g.Key, Score = n, Summary = $"{n} holes" });
                        break;
                    }
                }
            }
            return r.OrderByDescending(c => c.Score).ToList();
        }

        /// <summary>Part (chuỗi block chứa nó) thuộc vai trò <paramref name="role"/>.</summary>
        public static bool In(IEnumerable<string> owners, string role)
            => !string.IsNullOrEmpty(role) && owners != null && owners.Any(o => Cmp.Equals(o, role));

        static string M(double mm) => (mm / 1000.0).ToString("0.#", Inv);
    }
}
