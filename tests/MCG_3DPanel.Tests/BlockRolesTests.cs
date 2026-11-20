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
