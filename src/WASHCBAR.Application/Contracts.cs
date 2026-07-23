using WASHCBAR.Domain;

namespace WASHCBAR.Application;

public interface IPlatformService
{
    PlatformInfo GetCurrent();
    Task<ToolStatus> DetectToolAsync(string executable, CancellationToken cancellationToken);
}

public interface ISafeProcessRunner
{
    Task<ProcessResult> RunAsync(ProcessCommand command, bool dryRun, CancellationToken cancellationToken);
}

public interface IExecutableLocator
{
    string? Resolve(string executable);
}

public interface IAwsProfileSource
{
    Task<IReadOnlyList<string>> GetProfileNamesAsync(CancellationToken cancellationToken);
}

public interface IDiagnosticsExporter
{
    Task<string> ExportAsync(DiagnosticsSnapshot snapshot, string destinationPath, CancellationToken cancellationToken);
}

public interface IUserSettingsStore
{
    Task<UserSettings> LoadAsync(CancellationToken cancellationToken);
    Task SaveAsync(UserSettings settings, CancellationToken cancellationToken);
    Task ClearAsync(CancellationToken cancellationToken);
}

public sealed record ApplicationOptions(string? DefaultSsoStartUrl, string? SsoSetupGuidance);
public sealed record UserSettings(string? LastRepositoryUrl, string? LastSsoStartUrl);
public sealed record PreflightSnapshot(PlatformInfo Platform, string? PackageManager, IReadOnlyDictionary<string, ToolStatus> Tools, IReadOnlyList<string> Profiles);
public sealed record DiagnosticsSnapshot(string ApplicationVersion, PlatformInfo Platform, string? PackageManager, IReadOnlyDictionary<string, string?> ToolVersions, string? Profile, string Region, AwsIdentity? Identity, GitHelperStatus? GitHelper, IReadOnlyList<string> Guidance);
