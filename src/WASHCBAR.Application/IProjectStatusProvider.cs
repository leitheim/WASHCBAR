using WASHCBAR.Domain;

namespace WASHCBAR.Application;

public interface IProjectStatusProvider
{
    ProjectStatus GetStatus();
}
