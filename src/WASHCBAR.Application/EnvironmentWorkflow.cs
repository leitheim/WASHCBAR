using System.Text.Json;
using WASHCBAR.Domain;

namespace WASHCBAR.Application;

public interface IEnvironmentWorkflow
{
    Task<PreflightSnapshot> PreflightAsync(CancellationToken cancellationToken);
    Task<(AwsIdentity? Identity, ProcessResult Result)> ValidateIdentityAsync(string profile, string region, bool dryRun, CancellationToken cancellationToken);
    Task<GitHelperStatus> InspectGitHelperAsync(string region, bool dryRun, CancellationToken cancellationToken);
    Task<IReadOnlyList<ProcessResult>> RepairGitHelperAsync(string profile, string region, bool dryRun, CancellationToken cancellationToken);
    Task<IReadOnlyList<ProcessResult>> ResetGitHelperAsync(string region, bool dryRun, CancellationToken cancellationToken);
    Task<ProcessResult> LoginAsync(string profile, bool dryRun, CancellationToken cancellationToken);
    Task<ProcessResult> ConfigureSsoAsync(string profile, bool dryRun, CancellationToken cancellationToken);
    Task<ProcessResult> TestRepositoryAsync(string url, string region, bool dryRun, CancellationToken cancellationToken);
    Task<IReadOnlyList<ProcessResult>> CloneRepositoryAsync(string url, string region, string localPath, bool dryRun, CancellationToken cancellationToken);
}

public sealed class EnvironmentWorkflow(IPlatformService platform, IAwsProfileSource profiles, ISafeProcessRunner runner, IExecutableLocator executableLocator) : IEnvironmentWorkflow
{
    public async Task<PreflightSnapshot> PreflightAsync(CancellationToken cancellationToken)
    {
        PlatformInfo current = platform.GetCurrent();
        string[] managers = current.OperatingSystem switch
        {
            OperatingSystemKind.Windows => ["winget"], OperatingSystemKind.MacOS => ["brew"],
            OperatingSystemKind.Linux => ["apt-get", "dnf", "pacman", "zypper"], _ => [],
        };
        string[] names = [.. managers, "pwsh", "git", "aws"];
        ToolStatus[] statuses = await Task.WhenAll(names.Select(name => platform.DetectToolAsync(name, cancellationToken))).ConfigureAwait(false);
        string? manager = PackageManagerSelector.Select(current.OperatingSystem, statuses);
        return new(current, manager, statuses.ToDictionary(static status => status.Name), await profiles.GetProfileNamesAsync(cancellationToken).ConfigureAwait(false));
    }

    public async Task<(AwsIdentity? Identity, ProcessResult Result)> ValidateIdentityAsync(string profile, string region, bool dryRun, CancellationToken cancellationToken)
    {
        ProcessResult result = await runner.RunAsync(CommandFactory.AwsIdentity(profile, region), dryRun, cancellationToken).ConfigureAwait(false);
        if (result.ExitCode != 0 || dryRun) return (null, result);
        try
        {
            using JsonDocument json = JsonDocument.Parse(result.StandardOutput);
            return (new(json.RootElement.GetProperty("Account").GetString() ?? string.Empty, json.RootElement.GetProperty("Arn").GetString() ?? string.Empty), result);
        }
        catch (JsonException) { return (null, result with { StandardError = "AWS returned an invalid identity response." }); }
    }

    public async Task<GitHelperStatus> InspectGitHelperAsync(string region, bool dryRun, CancellationToken cancellationToken)
    {
        ProcessResult helper = await runner.RunAsync(CommandFactory.InspectGit(region, "helper"), dryRun, cancellationToken).ConfigureAwait(false);
        ProcessResult path = await runner.RunAsync(CommandFactory.InspectGit(region, "UseHttpPath"), dryRun, cancellationToken).ConfigureAwait(false);
        ProcessResult interactive = await runner.RunAsync(CommandFactory.InspectGit(region, "interactive"), dryRun, cancellationToken).ConfigureAwait(false);
        return GitHelperAnalyzer.Analyze(helper.StandardOutput.Split('\n'), path.StandardOutput.Split('\n'), interactive.StandardOutput.Split('\n'));
    }

    public async Task<IReadOnlyList<ProcessResult>> RepairGitHelperAsync(string profile, string region, bool dryRun, CancellationToken cancellationToken) =>
        [await runner.RunAsync(CommandFactory.ClearInheritedHelper(region), dryRun, cancellationToken).ConfigureAwait(false), await runner.RunAsync(CommandFactory.RepairHelper(profile, region, executableLocator.Resolve("aws") ?? throw new InvalidOperationException("AWS CLI executable could not be resolved.")), dryRun, cancellationToken).ConfigureAwait(false), await runner.RunAsync(CommandFactory.RepairUseHttpPath(region), dryRun, cancellationToken).ConfigureAwait(false), await runner.RunAsync(CommandFactory.RepairInteractive(region), dryRun, cancellationToken).ConfigureAwait(false), await runner.RunAsync(CommandFactory.RemoveGcmProvider(region), dryRun, cancellationToken).ConfigureAwait(false)];
    public async Task<IReadOnlyList<ProcessResult>> ResetGitHelperAsync(string region, bool dryRun, CancellationToken cancellationToken)
    {
        var results = new List<ProcessResult>();
        foreach (ProcessCommand command in CommandFactory.ResetGitHelper(region))
        {
            if (dryRun)
            {
                results.Add(await runner.RunAsync(command, true, cancellationToken).ConfigureAwait(false));
                continue;
            }

            string setting = command.Arguments[^1].Split('.').Last();
            ProcessResult inspection = await runner.RunAsync(CommandFactory.InspectGit(region, setting), false, cancellationToken).ConfigureAwait(false);
            if (inspection.ExitCode is null)
            {
                results.Add(inspection);
                continue;
            }

            if (inspection.ExitCode == 0 && !string.IsNullOrWhiteSpace(inspection.StandardOutput))
            {
                results.Add(await runner.RunAsync(command, false, cancellationToken).ConfigureAwait(false));
            }
        }

        return results;
    }
    public Task<ProcessResult> LoginAsync(string profile, bool dryRun, CancellationToken cancellationToken) => runner.RunAsync(CommandFactory.AwsSsoLogin(profile), dryRun, cancellationToken);
    public Task<ProcessResult> ConfigureSsoAsync(string profile, bool dryRun, CancellationToken cancellationToken) => runner.RunAsync(CommandFactory.AwsConfigureSso(profile), dryRun, cancellationToken);
    public Task<ProcessResult> TestRepositoryAsync(string url, string region, bool dryRun, CancellationToken cancellationToken) => runner.RunAsync(CommandFactory.RepositoryTest(url, region), dryRun, cancellationToken);
    public async Task<IReadOnlyList<ProcessResult>> CloneRepositoryAsync(string url, string region, string localPath, bool dryRun, CancellationToken cancellationToken)
    {
        ProcessResult clone = await runner.RunAsync(CommandFactory.CloneRepository(url, region, localPath), dryRun, cancellationToken).ConfigureAwait(false);
        if (dryRun || clone.ExitCode != 0) return [clone];
        ProcessResult status = await runner.RunAsync(CommandFactory.RepositoryStatus(localPath), false, cancellationToken).ConfigureAwait(false);
        return [clone, status];
    }
}

public static class PackageManagerSelector
{
    public static string? Select(OperatingSystemKind operatingSystem, IEnumerable<ToolStatus> tools)
    {
        string[] preference = operatingSystem switch { OperatingSystemKind.Windows => ["winget"], OperatingSystemKind.MacOS => ["brew"], OperatingSystemKind.Linux => ["apt-get", "dnf", "pacman", "zypper"], _ => [] };
        return preference.FirstOrDefault(name => tools.Any(tool => tool.Name == name && tool.IsAvailable));
    }
}
