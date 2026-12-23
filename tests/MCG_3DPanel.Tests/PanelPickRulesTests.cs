using System.Collections.Generic;
using MCG_3DPanel.Services.Detail;
using Xunit;

public class PanelPickRulesTests
{
    static IList<P2> Poly(params double[] v)
    {
        var l = new List<P2>();
        for (int i = 0; i < v.Length; i += 2) l.Add(new P2(v[i], v[i + 1]));
        return l;
    }

    // Tấm lớn 1000×1000 và tấm chữ L nhỏ hơn có khung bao đè lên góc dưới trái của nó nhưng không có tấm ở đó.
    static readonly IList<P2> Big = Poly(0, 0, 1000, 0, 1000, 1000, 0, 1000);
    static readonly IList<P2> Ell = Poly(-500, -500, 200, -500, 200, -100, -300, -100, -300, 200, -500, 200);

    [Fact]
    public void PointOnPlate_BeatsSmallerBoxWithoutPlateThere() =>
        Assert.Equal(1, PanelPickRules.Choose(new P2(100, 100), new[] { (Ell, 490000.0), (Big, 1000000.0) }));

    [Fact]
    public void PointOffEveryPlate_TakesNearestPlate() =>
        Assert.Equal(1, PanelPickRules.Choose(new P2(100, -10), new[] { (Ell, 490000.0), (Big, 1000000.0) }));

    [Fact]
    public void PointOnBothPlates_TakesSmallerBox() =>
        Assert.Equal(1, PanelPickRules.Choose(new P2(50, 50), new[] { (Big, 1000000.0), (Poly(0, 0, 100, 0, 100, 100, 0, 100), 10000.0) }));

    [Fact]
    public void UnreadableOutline_StillUsableWhenAlone_ButLosesToPlateUnderPoint()
    {
        Assert.Equal(0, PanelPickRules.Choose(new P2(100, 100), new (IList<P2>, double)[] { (null, 5.0) }));
        Assert.Equal(1, PanelPickRules.Choose(new P2(100, 100), new (IList<P2>, double)[] { (null, 5.0), (Big, 1000000.0) }));
        Assert.Equal(-1, PanelPickRules.Choose(new P2(0, 0), new (IList<P2>, double)[0]));
    }
}
