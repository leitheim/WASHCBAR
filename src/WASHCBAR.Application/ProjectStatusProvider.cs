using WASHCBAR.Domain;

namespace WASHCBAR.Application;

public sealed class ProjectStatusProvider : IProjectStatusProvider
{
    public ProjectStatus GetStatus() => new(
        "Dev Environment Helper",
        "Project foundation is ready.");
}
