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
        private string _owner;
        /// <summary>Block chứa trực tiếp = phần tử cuối của <see cref="Owners"/> (hoặc gán thẳng khi không có chuỗi).</summary>
        public string Owner { get => _owner ?? (Owners.Count > 0 ? Owners[Owners.Count - 1] : null); set => _owner = value; }
        /// <summary>Tên block từ block panel (phần tử 0) xuống block chứa trực tiếp.</summary>
        public List<string> Owners { get; set; } = new List<string>();
        internal IReadOnlyList<string> Chain => Owners.Count > 0 ? (IReadOnlyList<string>)Owners : new[] { Owner };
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
        public override string ToString() => Block == null ? Summary : Block + " — " + Summary;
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
            var topPart = DeckPart(list);
            string topDirect = topPart?.Owner;
            // Structure: nét AM_0 NGOÀI block chứa tấm boong (701: boong + viền lỗ vẽ AM_0 trong block Top Plate — review 2026-11-23).
            var strGroup = list.Where(p => IsMember(p) && !ReferenceEquals(p, topPart) && !In(p.Chain, topDirect))
                               .GroupBy(p => p.Owner, Cmp).OrderByDescending(g => g.Sum(p => p.Length)).FirstOrDefault();
            var topGroup = topPart == null ? new List<RolePart>() : list.Where(p => Cmp.Equals(p.Owner, topDirect)).ToList();
            // Nâng lên block cha CAO NHẤT chưa chứa vai trò kia: bản vẽ phẳng ⇒ block con cấp 1 (như luật cũ, lỗ khoét trong block lồng
            // của Top Plate vẫn thuộc vùng boong); có block trung gian ⇒ dừng ngay dưới nó.
            string top = topPart == null ? null : Lift(topPart, strGroup?.ToList() ?? new List<RolePart>());
            string str = strGroup == null ? null : Lift(strGroup.First(), topGroup);
            string lash = list.Where(p => p.Circle && !In(p.Chain, top) && !In(p.Chain, str))
                              .GroupBy(p => p.Owner, Cmp).OrderByDescending(g => g.Count()).FirstOrDefault()?.Key;
            return new RoleSet { TopPlate = top, Structure = str, LashingHole = lash };
        }

        /// <summary>Tấm boong: polyline layer "0" lớn nhất; không có (701-series vẽ boong trên AM_0, layer 0 chỉ còn lỗ Ø80) ⇒ part AM_0
        /// diện tích lớn nhất.</summary>
        static RolePart DeckPart(List<RolePart> list)
            => list.Where(IsPlate).OrderByDescending(p => p.Area).FirstOrDefault()
               ?? list.Where(p => IsMember(p) && !p.Circle).OrderByDescending(p => p.Area).FirstOrDefault();

        /// <summary>Từ block chứa trực tiếp của <paramref name="rep"/>, đi lên tới block cha cao nhất (không tính block panel) mà không part
        /// nào của <paramref name="avoid"/> nằm trong.</summary>
        static string Lift(RolePart rep, List<RolePart> avoid)
        {
            var chain = rep.Chain;
            int k = chain.Count - 1;
            string best = chain[k];
            for (int i = k - 1; i >= 1; i--)
            {
                string a = chain[i];
                if (avoid.Any(p => In(p.Chain, a))) break;
                best = a;
            }
            return best;
        }

        /// <summary>Vai trò đã lưu còn khớp block có thật ⇒ dùng; không ⇒ tự chọn lại + <paramref name="note"/>.</summary>
        public static RoleSet Resolve(RoleSet saved, IEnumerable<RolePart> parts, out string note)
        {
            note = null;
            var list = (parts ?? Enumerable.Empty<RolePart>()).ToList();
            if (saved == null) return AutoPick(list);
            var owners = new HashSet<string>(list.SelectMany(p => p.Chain).Where(o => !string.IsNullOrEmpty(o)), Cmp);
            var missing = new[] { saved.TopPlate, saved.Structure }.Where(n => string.IsNullOrEmpty(n) || !owners.Contains(n)).ToList();
            if (!string.IsNullOrEmpty(saved.LashingHole) && !owners.Contains(saved.LashingHole)) missing.Add(saved.LashingHole);
            if (missing.Count == 0) return saved;
            note = $"The saved block roles no longer match ({string.Join(", ", missing.Select(m => string.IsNullOrEmpty(m) ? "empty" : m))} renamed?) — chosen again by content.";
            return AutoPick(list);
        }

        /// <summary>Ứng viên cho 1 vai trò: chỉ block có nội dung đúng vai trò, điểm giảm dần.</summary>
        public static List<RoleCandidate> Candidates(Role role, IEnumerable<RolePart> parts)
        {
            bool anyPlate = (parts ?? Enumerable.Empty<RolePart>()).Any(IsPlate);   // 701: không có tấm layer 0
            // Mỗi block ở mọi tầng (trừ block panel khi part nằm sâu hơn) là 1 ứng viên, tính trên toàn bộ part bên trong nó.
            var groups = (parts ?? Enumerable.Empty<RolePart>()).Where(p => !string.IsNullOrEmpty(p.Owner))
                .SelectMany(p => (p.Chain.Count > 1 ? p.Chain.Skip(1) : p.Chain).Distinct(Cmp).Select(b => (Block: b, Part: p)))
                .GroupBy(x => x.Block, x => x.Part, Cmp);
            var r = new List<RoleCandidate>();
            foreach (var g in groups)
            {
                switch (role)
                {
                    case Role.TopPlate:
                    {
                        // Không block nào có tấm layer 0 (701) ⇒ xét tấm AM_0 lớn nhất của block.
                        var big = anyPlate ? g.Where(IsPlate).OrderByDescending(p => p.Area).FirstOrDefault()
                                           : g.Where(p => IsMember(p) && !p.Circle).OrderByDescending(p => p.Area).FirstOrDefault();
                        if (big == null) continue;
                        int holes = g.Count(p => p.Layer == LayerTopPlate) - (big.Layer == LayerTopPlate ? 1 : 0);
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

        /// <summary>Nút Pick trên tab Input: người dùng bấm 1 nét có chuỗi block <paramref name="chain"/> (block panel → block chứa trực tiếp).
        /// Trả block cao nhất trong chuỗi là ứng viên của <paramref name="role"/> mà chưa chứa vai trò kia (cùng luật nâng như tự chọn);
        /// không có ⇒ null.</summary>
        public static string FromPick(IReadOnlyList<string> chain, Role role, RoleSet current, IEnumerable<RolePart> parts)
        {
            if (chain == null || chain.Count == 0) return null;
            var list = (parts ?? Enumerable.Empty<RolePart>()).ToList();
            var cand = new HashSet<string>(Candidates(role, list).Select(c => c.Block), Cmp);
            var avoidRoles = role == Role.TopPlate ? new[] { current?.Structure }
                           : role == Role.Structure ? new[] { current?.TopPlate }
                           : new[] { current?.TopPlate, current?.Structure };
            var avoid = list.Where(p => avoidRoles.Any(r => In(p.Chain, r))).ToList();
            string best = null;
            for (int i = chain.Count - 1; i >= (chain.Count > 1 ? 1 : 0); i--)
            {
                string a = chain[i];
                if (avoid.Any(p => In(p.Chain, a))) break;
                if (cand.Contains(a)) best = a;
            }
            return best;
        }

        /// <summary>Part (chuỗi block chứa nó) thuộc vai trò <paramref name="role"/>.</summary>
        /// <remarks>Vai trò là CHÍNH block panel (nét vẽ thẳng trong panel): chỉ part nằm trực tiếp trong panel thuộc vai trò đó — part trong
        /// block con không (như luật cũ; review 2026-11-23).</remarks>
        public static bool In(IEnumerable<string> owners, string role)
        {
            if (string.IsNullOrEmpty(role) || owners == null) return false;
            var l = owners as IReadOnlyList<string> ?? owners.ToList();
            if (l.Count > 0 && Cmp.Equals(l[0], role)) return l.Count == 1;
            for (int i = 1; i < l.Count; i++) if (Cmp.Equals(l[i], role)) return true;
            return false;
        }

        static string M(double mm) => (mm / 1000.0).ToString("0.#", Inv);
    }
}
