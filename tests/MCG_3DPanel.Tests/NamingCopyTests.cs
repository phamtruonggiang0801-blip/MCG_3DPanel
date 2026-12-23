using MCG_3DPanel.Naming;
using Xunit;

public class NamingCopyTests
{
    // BUG-05: 5 cột như trên bảng.
    [Fact] public void Header_HasLength() => Assert.Equal("Panel\tName\tSize\tLength\tKind", NamingCopy.Header);
    [Fact] public void Row_HasLengthInMillimetres()
        => Assert.Equal("7D-16P_Assy\tL1\tWEB 374x6.0\t12001\tWeb", NamingCopy.Row("7D-16P_Assy", "L1", "WEB 374x6.0", 12000.6, "Web"));
}
