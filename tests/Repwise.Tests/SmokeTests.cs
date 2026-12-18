namespace Repwise.Tests;

public class SmokeTests
{
    [Fact]
    public void Core_assembly_loads()
    {
        Assert.NotNull(typeof(Repwise.Core.AssemblyMarker).Assembly);
    }
}
