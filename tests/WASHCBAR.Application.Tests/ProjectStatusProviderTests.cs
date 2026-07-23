using WASHCBAR.Application;

namespace WASHCBAR.Application.Tests;

public sealed class ProjectStatusProviderTests
{
    [Fact]
    public void GetStatusReturnsFoundationMessage()
    {
        var subject = new ProjectStatusProvider();

        var result = subject.GetStatus();

        Assert.Equal("Dev Environment Helper", result.Heading);
        Assert.Equal("Project foundation is ready.", result.Message);
    }
}
