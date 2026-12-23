using MCG_3DPanel.Services.Classify;
using Xunit;

public class OutlineClosureTests
{
    // 7D-17C 38DDC: đỉnh đầu / cuối lệch do làm tròn.
    [Fact] public void RoundingGap_Closed() => Assert.True(OutlineClosure.IsClosed(0.0003, 73174));

    // 7D-14P 40A46: biên boong 44 m vẽ hở 0.80 mm ⇒ boong biến mất (test trực tiếp 2026-12-22).
    [Fact] public void DeckOutline_SmallDraftingGap_Closed() => Assert.True(OutlineClosure.IsClosed(0.8017, 44423));

    // Kẹp dây 3E2E8: nét hở thật 1 mm trên 31 mm.
    [Fact] public void SmallFitting_SameGap_Open() => Assert.False(OutlineClosure.IsClosed(1.0, 31));

    [Fact] public void LongOutline_GapOverOneMillimetre_Open() => Assert.False(OutlineClosure.IsClosed(1.5, 73174));

    // BUG-02: 3EBFB / 38EAC / 3F963 — polyline kín 2 đỉnh trùng nhau.
    [Fact] public void TwoEqualVertices_Degenerate() => Assert.True(OutlineClosure.IsDegenerate(2, 0, 0));
    [Fact] public void TwoVertexLineClosed_Degenerate() => Assert.True(OutlineClosure.IsDegenerate(2, 0, 500));
    // Hai cung tròn khép kín (2 đỉnh có bulge) là vòng tròn thật.
    [Fact] public void TwoArcCircle_NotDegenerate() => Assert.False(OutlineClosure.IsDegenerate(2, 5026, 251));
    [Fact] public void ThinPlate_NotDegenerate() => Assert.False(OutlineClosure.IsDegenerate(4, 2244, 760));
}
