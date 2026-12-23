using System.Collections.Generic;
using System.Linq;
using MCG_3DPanel.Services.Classify;
using Xunit;

public class BlockRolesTests
{
    static RolePart Plate(string owner, double w, double h, double x = 0, double y = 0) => new RolePart
    { Owner = owner, Layer = "0", Area = w * h, MinX = x, MinY = y, MaxX = x + w, MaxY = y + h };
    static RolePart Member(string owner, double len) => new RolePart { Owner = owner, Layer = "Mechanical-AM_0", Length = len, Area = len * 10 };
    static RolePart Hole(string owner) => new RolePart { Owner = owner, Layer = "0", Circle = true, Area = 5000 };

    static List<RolePart> Flat(string top, string str, string lash) => new List<RolePart>
    {
        Plate(top, 16300, 13400), Plate(top, 100, 100), Member(str, 5000), Member(str, 5000), Member(str, 5000),
        Hole(lash), Hole(lash), Hole(lash), Hole(lash),
    };

    [Fact]
    public void AutoPick_FlatLayout()
    {
        var r = BlockRoles.AutoPick(Flat("P_Top Plate", "P_Structure", "P_Lashing Hole"));
        Assert.Equal("P_Top Plate", r.TopPlate);
        Assert.Equal("P_Structure", r.Structure);
        Assert.Equal("P_Lashing Hole", r.LashingHole);
    }

    [Fact]
    public void AutoPick_Nested_SameAsFlat()
    {
        var r = BlockRoles.AutoPick(Flat("TP", "ST", "LH"));
        Assert.Equal("TP", r.TopPlate);
        Assert.Equal("ST", r.Structure);
        Assert.Equal("LH", r.LashingHole);
    }

    [Fact]
    public void AutoPick_NoCircles_LashingNull()
    {
        var parts = new List<RolePart> { Plate("TP", 1000, 1000), Member("ST", 900) };
        Assert.Null(BlockRoles.AutoPick(parts).LashingHole);
    }

    [Fact]
    public void Resolve_SavedValid_Used()
    {
        var saved = new RoleSet { TopPlate = "TP", Structure = "ST", LashingHole = null };
        var r = BlockRoles.Resolve(saved, Flat("TP", "ST", "LH"), out string note);
        Assert.Equal("ST", r.Structure);
        Assert.Null(r.LashingHole);
        Assert.Null(note);
    }

    [Fact]
    public void Resolve_SavedRenamed_AutoAndNote()
    {
        var saved = new RoleSet { TopPlate = "OLD_TP", Structure = "ST" };
        var r = BlockRoles.Resolve(saved, Flat("TP", "ST", "LH"), out string note);
        Assert.Equal("TP", r.TopPlate);
        Assert.Contains("no longer match", note);
    }

    [Fact]
    public void Candidates_TopPlate_OnlyLayer0Blocks_Ranked()
    {
        var parts = Flat("TP", "ST", "LH");
        parts.Add(Plate("SMALL", 500, 500));
        for (int i = 0; i < 5; i++) parts.Add(Plate("TP", 50, 50));
        var c = BlockRoles.Candidates(Role.TopPlate, parts);
        Assert.Equal("TP", c[0].Block);
        Assert.DoesNotContain(c, x => x.Block == "ST");
        Assert.Contains(c, x => x.Block == "SMALL");
        Assert.Equal("plate 16.3 × 13.4 m, 6 holes", c[0].Summary);
    }

    [Fact]
    public void Candidates_Structure_And_Lashing_Summaries()
    {
        var parts = Flat("TP", "ST", "LH");
        Assert.Equal("3 members, 15 m", BlockRoles.Candidates(Role.Structure, parts)[0].Summary);
        Assert.Equal("4 holes", BlockRoles.Candidates(Role.LashingHole, parts).Single(x => x.Block == "LH").Summary);
    }

    [Fact] public void In_CaseInsensitive() => Assert.True(BlockRoles.In(new[] { "Wrap", "tp" }, "TP"));
    [Fact] public void In_NullRole_False() => Assert.False(BlockRoles.In(new[] { "TP" }, null));

    [Fact]
    public void Json_RoundTrip()
    {
        var r = RoleSet.FromJson(RoleSet.ToJson(new RoleSet { TopPlate = "A", Structure = "B", LashingHole = null }));
        Assert.Equal("A", r.TopPlate); Assert.Equal("B", r.Structure); Assert.Null(r.LashingHole);
    }

    [Fact] public void Json_Broken_Null() => Assert.Null(RoleSet.FromJson("{broken"));

    [Fact] public void PanelName_StripsAssy() => Assert.Equal("7D-16P", PanelNames.Panel("7D-16P_Assy"));
    [Fact] public void PanelName_Other_Unchanged() => Assert.Equal("CAS-0062242", PanelNames.Panel("CAS-0062242"));
}

public class BlockRolesLiftTests
{
    static RolePart P(string layer, double area, double len, bool circle, params string[] chain) => new RolePart
    { Owners = chain.ToList(), Layer = layer, Area = area, Length = len, Circle = circle, MaxX = 16300, MaxY = 13400 };

    // Bản vẽ cũ: lỗ khoét trong block lồng bên trong _Top Plate vẫn thuộc vùng boong (như luật block cấp 1 cũ).
    [Fact]
    public void FlatWithNestedHoles_LiftsToLevel1()
    {
        var parts = new List<RolePart>
        {
            P("0", 2e8, 0, false, "PANEL", "P_Top Plate", "P_Plate"),
            P("0", 1e4, 0, false, "PANEL", "P_Top Plate", "P_Hole cut out"),
            P("Mechanical-AM_0", 5e4, 5000, false, "PANEL", "P_Structure"),
        };
        var r = BlockRoles.AutoPick(parts);
        Assert.Equal("P_Top Plate", r.TopPlate);
        Assert.Equal("P_Structure", r.Structure);
    }

    // Block trung gian: Assy → W → {TP, ST} — dừng dưới W (W chứa cả 2 vai trò).
    [Fact]
    public void Wrapper_StopsBelowCommonParent()
    {
        var parts = new List<RolePart>
        {
            P("0", 2e8, 0, false, "PANEL", "W", "TP"),
            P("Mechanical-AM_0", 5e4, 5000, false, "PANEL", "W", "ST"),
            P("Mechanical-AM_0", 5e4, 5000, false, "PANEL", "W", "ST", "CNR"),
        };
        var r = BlockRoles.AutoPick(parts);
        Assert.Equal("TP", r.TopPlate);
        Assert.Equal("ST", r.Structure);
        Assert.False(BlockRoles.In(parts[1].Owners, r.TopPlate));   // web KHÔNG thuộc vùng boong ⇒ không thành lỗ khoét
    }

    [Fact]
    public void Candidates_IncludeLiftedBlock()
    {
        var parts = new List<RolePart> { P("0", 2e8, 0, false, "PANEL", "P_Top Plate", "P_Plate"), P("Mechanical-AM_0", 5e4, 5000, false, "PANEL", "P_Structure") };
        Assert.Contains(BlockRoles.Candidates(Role.TopPlate, parts), c => c.Block == "P_Top Plate");
    }
}

public class BlockRolesPickTests
{
    static RolePart P(string layer, double area, double len, params string[] chain) => new RolePart
    { Owners = chain.ToList(), Layer = layer, Area = area, Length = len };

    static readonly List<RolePart> Wrapped = new List<RolePart>
    {
        P("0", 2e8, 0, "PANEL", "W", "TP"),
        P("Mechanical-AM_0", 5e4, 5000, "PANEL", "W", "ST"),
        P("Mechanical-AM_0", 5e4, 900, "PANEL", "W", "ST", "CNR"),
    };

    // Bấm vào nét trong CNR (lồng trong ST) khi chọn Structure ⇒ ST (block cao nhất chưa chứa Top Plate), không phải CNR hay W.
    [Fact]
    public void Pick_DeepInStructure_LiftsToStructure()
    {
        var roles = BlockRoles.AutoPick(Wrapped);
        Assert.Equal("ST", BlockRoles.FromPick(new[] { "PANEL", "W", "ST", "CNR" }, Role.Structure, roles, Wrapped));
    }

    [Fact]
    public void Pick_NotACandidate_Null()
    {
        var roles = BlockRoles.AutoPick(Wrapped);
        Assert.Null(BlockRoles.FromPick(new[] { "PANEL", "W", "TP" }, Role.Structure, roles, Wrapped));   // TP không có nét AM_0
    }

    [Fact]
    public void Candidate_None_ToString() => Assert.Equal("None", new RoleCandidate { Block = null, Summary = "None" }.ToString());
}

public class BlockRolesReviewTests
{
    static RolePart P(string layer, double area, double len, bool circle, params string[] chain) => new RolePart
    { Owners = chain.ToList(), Layer = layer, Area = area, Length = len, Circle = circle, MaxX = 16000, MaxY = 13000 };

    // 701-series: boong vẽ AM_0, layer 0 chỉ có lỗ Ø80 trong block Top Plate (review 2026-11-23, Critical 1).
    static List<RolePart> Series701() => new List<RolePart>
    {
        P("Mechanical-AM_0", 2e8, 16000, false, "PANEL", "TP"),
        P("0", 5000, 80, true, "PANEL", "TP"), P("0", 5000, 80, true, "PANEL", "TP"),
        P("Mechanical-AM_0", 5e4, 5000, false, "PANEL", "ST"), P("Mechanical-AM_0", 5e4, 5000, false, "PANEL", "ST"),
    };

    [Fact]
    public void Series701_DeckOnAm0_TopPlateFound_NoLashing()
    {
        var r = BlockRoles.AutoPick(Series701());
        Assert.Equal("TP", r.TopPlate);
        Assert.Equal("ST", r.Structure);
        Assert.Null(r.LashingHole);
        Assert.Contains(BlockRoles.Candidates(Role.TopPlate, Series701()), c => c.Block == "TP");
    }

    // Boong vẽ thẳng trong block panel, kết cấu trong block con (review Important 2): web KHÔNG thuộc vùng boong.
    [Fact]
    public void DeckDirectlyInPanel_WebsNotInTop()
    {
        var parts = new List<RolePart>
        {
            P("0", 2e8, 0, false, "PANEL"),
            P("Mechanical-AM_0", 5e4, 5000, false, "PANEL", "ST"),
        };
        var r = BlockRoles.AutoPick(parts);
        Assert.Equal("PANEL", r.TopPlate);
        Assert.True(BlockRoles.In(parts[0].Owners, r.TopPlate));
        Assert.False(BlockRoles.In(parts[1].Owners, r.TopPlate));
    }

    // Top Plate chứa nhiều nét AM_0 (viền lỗ) hơn tổng kết cấu (review Important 3): Structure KHÔNG được trùng Top Plate.
    [Fact]
    public void TopPlateWithManyAm0Outlines_StructureIsNotTopPlate()
    {
        var parts = new List<RolePart>
        {
            P("0", 2e8, 0, false, "PANEL", "TP"),
            P("Mechanical-AM_0", 1e4, 9000, false, "PANEL", "TP"), P("Mechanical-AM_0", 1e4, 9000, false, "PANEL", "TP"),
            P("Mechanical-AM_0", 5e4, 5000, false, "PANEL", "ST"),
        };
        var r = BlockRoles.AutoPick(parts);
        Assert.Equal("TP", r.TopPlate);
        Assert.Equal("ST", r.Structure);
    }
}

/// <summary>Boong vẽ AM_0 nhưng block fitting có mảnh nhỏ layer "0" (test 2026-12-22: 7D-16S / 15P / 14P / 15C dựng mảnh 0.002–0.008 m²
/// làm Top Plate, boong ~90–136 m² biến mất).</summary>
public class BlockRolesAm0DeckTests
{
    static RolePart P(string layer, double area, double len, bool circle, params string[] chain) => new RolePart
    { Owners = chain.ToList(), Layer = layer, Area = area, Length = len, Circle = circle };

    static List<RolePart> Panel(params string[] fitting) => new List<RolePart>
    {
        P("Mechanical-AM_0", 114.1e6, 12300, false, "PANEL", "TP"),
        P("0", 5027, 80, true, "PANEL", "TP"),
        P("Mechanical-AM_0", 6e4, 10000, false, "PANEL", "ST"),
        P("Mechanical-AM_0", 6e4, 8000, false, "PANEL", "ST"),
        P("0", 8358, 840, false, fitting),
    };

    // 7D-15P / 14P / 15C: mảnh nằm trong CNR của Structure.
    [Fact]
    public void SmallLayer0PlateInStructure_DeckBlockIsTopPlate()
    {
        var r = BlockRoles.AutoPick(Panel("PANEL", "ST", "CNR75"));
        Assert.Equal("TP", r.TopPlate);
        Assert.Equal("ST", r.Structure);
    }

    // 7D-16S: mảnh nằm trong block fitting ngoài Structure.
    [Fact]
    public void SmallLayer0PlateInOtherBlock_DeckBlockIsTopPlate()
        => Assert.Equal("TP", BlockRoles.AutoPick(Panel("PANEL", "Wire guide support", "Locking", "CAS")).TopPlate);

    [Fact]
    public void Candidates_SmallLayer0Plate_DeckBlockFirst()
        => Assert.Equal("TP", BlockRoles.Candidates(Role.TopPlate, Panel("PANEL", "ST", "CNR75"))[0].Block);

    // File đã build bằng bản lỗi mang sẵn vai trò sai (Write2DRoles) ⇒ phải tự chọn lại, không thì Rebuild / Update vẫn mất boong.
    [Fact]
    public void Resolve_SavedTopPlateIsOnlyAFitting_ChosenAgainWithNote()
    {
        var saved = new RoleSet { TopPlate = "CNR75", Structure = "ST" };
        var r = BlockRoles.Resolve(saved, Panel("PANEL", "ST", "CNR75"), out string note);
        Assert.Equal("TP", r.TopPlate);
        Assert.Contains("CNR75", note);
    }

    [Fact]
    public void Resolve_SavedTopPlateHoldsAm0Deck_Kept()
    {
        var saved = new RoleSet { TopPlate = "TP", Structure = "ST" };
        Assert.Same(saved, BlockRoles.Resolve(saved, Panel("PANEL", "ST", "CNR75"), out string note));
        Assert.Null(note);
    }

    // Người dùng chọn một tấm khác cùng cỡ với boong ⇒ tôn trọng.
    [Fact]
    public void Resolve_SavedOtherPlateOfSimilarSize_Kept()
    {
        var parts = Panel("PANEL", "ST", "CNR75");
        parts.Add(P("Mechanical-AM_0", 90e6, 12000, false, "PANEL", "TP_ALT"));
        var saved = new RoleSet { TopPlate = "TP_ALT", Structure = "ST" };
        Assert.Same(saved, BlockRoles.Resolve(saved, parts, out _));
    }

    // BUG-03 / checklist I1: Build không được làm bản 2D thành "chưa lưu" khi vai trò chỉ là kết quả tự chọn.
    static RoleSet Used() => new RoleSet { TopPlate = "T", Structure = "S", LashingHole = "L" };
    [Fact] public void Store_AutoPicked_PanelNamedAssy_No() => Assert.False(BlockRoles.ShouldStore(null, Used(), "7D-16P_Assy"));
    [Fact] public void Store_AutoPicked_PanelWithoutAssyName_Yes() => Assert.True(BlockRoles.ShouldStore(null, Used(), "Panel 5"));
    [Fact] public void Store_SameAsSaved_No() => Assert.False(BlockRoles.ShouldStore(Used(), Used(), "Panel 5"));
    [Fact] public void Store_SavedWasWrong_Yes()
        => Assert.True(BlockRoles.ShouldStore(new RoleSet { TopPlate = "CNR75", Structure = "S", LashingHole = "L" }, Used(), "7D-15P_Assy"));
}
