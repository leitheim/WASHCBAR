using WASHCBAR.Infrastructure;

namespace WASHCBAR.Infrastructure.Tests;

public sealed class AssemblyBoundaryTests
{
    [Fact]
    public void InfrastructureAssemblyIsLoadable()
    {
        Assert.Equal("WASHCBAR.Infrastructure", typeof(InfrastructureAssemblyMarker).Assembly.GetName().Name);
    }
}
