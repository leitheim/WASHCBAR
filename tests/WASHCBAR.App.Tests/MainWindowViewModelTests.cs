using System.Collections.Specialized;
using WASHCBAR.App.ViewModels;
using WASHCBAR.Application;
using WASHCBAR.Domain;

namespace WASHCBAR.App.Tests;

public sealed class MainWindowViewModelTests
{
    [Fact]
    public async Task VerifySetupPreservesTheUserSelectedProfileWhenProfilesRefresh()
    {
        var workflow = new TestEnvironmentWorkflow();
        MainWindowViewModel viewModel = CreateViewModel(workflow);
        await viewModel.RunPreflightCommand.ExecuteAsync(null);
        viewModel.SelectedProfile = "team-b";
        viewModel.Profiles.CollectionChanged += (_, change) =>
        {
            if (change.Action == NotifyCollectionChangedAction.Reset) viewModel.SelectedProfile = null;
        };

        await viewModel.VerifySetupCommand.ExecuteAsync(null);

        Assert.Equal("team-b", viewModel.SelectedProfile);
        Assert.Equal(["team-b"], workflow.ValidatedProfiles);
    }

    [Fact]
    public void EditableFieldsStartWithVisibleReplaceableDefaults()
    {
        MainWindowViewModel viewModel = CreateViewModel(new TestEnvironmentWorkflow());

        Assert.Equal(MainWindowViewModel.DefaultSsoStartUrl, viewModel.SsoStartUrl);
        Assert.Equal(MainWindowViewModel.RepositoryUrlPlaceholder, viewModel.RepositoryUrl);
        Assert.Equal(@"C:\git\<YourValue>", viewModel.LocalRepositoryPath);
    }

    [Fact]
    public async Task PreflightExplainsWhyMicrosoftAppInstallerMayBeMissing()
    {
        MainWindowViewModel viewModel = CreateViewModel(new TestEnvironmentWorkflow(null));

        await viewModel.RunPreflightCommand.ExecuteAsync(null);

        Assert.Contains("Windows Sandbox, Windows Server, or older/customized enterprise and VM images", viewModel.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InstallMissingKeepsInstallingRemainingToolsWhenAnEarlierOneThrows()
    {
        var runner = new ThrowingThenSucceedingProcessRunner();
        MainWindowViewModel viewModel = CreateViewModel(new TestEnvironmentWorkflow(toolsAvailable: false), runner);
        await viewModel.RunPreflightCommand.ExecuteAsync(null);

        await viewModel.InstallMissingCommand.ExecuteAsync(null);

        Assert.Equal(3, runner.AttemptCount);
        Assert.Contains("Approved executable is blocked by local policy", viewModel.Output, StringComparison.Ordinal);
    }

    private static MainWindowViewModel CreateViewModel(TestEnvironmentWorkflow workflow, ISafeProcessRunner? runner = null) => new(
        workflow,
        runner ?? new TestProcessRunner(),
        new TestDiagnosticsExporter(),
        new TestUserInteractionService(),
        new TestPlatformService(),
        new TestExecutableLocator(),
        new(null, null),
        new TestUserSettingsStore(),
        new(null, null));

    private sealed class TestEnvironmentWorkflow(string? packageManager = "winget", bool toolsAvailable = true) : IEnvironmentWorkflow
    {
        public List<string> ValidatedProfiles { get; } = [];

        public Task<PreflightSnapshot> PreflightAsync(CancellationToken cancellationToken) => Task.FromResult(new PreflightSnapshot(
            new(OperatingSystemKind.Windows, "x64"),
            packageManager,
            new Dictionary<string, ToolStatus>
            {
                ["winget"] = new("winget", packageManager is not null, packageManager is null ? null : "1"),
                ["pwsh"] = new("pwsh", toolsAvailable, toolsAvailable ? "7" : null),
                ["git"] = new("git", toolsAvailable, toolsAvailable ? "2" : null),
                ["aws"] = new("aws", toolsAvailable, toolsAvailable ? "2" : null),
            },
            ["team-a", "team-b"]));

        public Task<(AwsIdentity? Identity, ProcessResult Result)> ValidateIdentityAsync(string profile, string region, bool dryRun, CancellationToken cancellationToken)
        {
            ValidatedProfiles.Add(profile);
            return Task.FromResult<(AwsIdentity?, ProcessResult)>((new("123456789012", "arn:aws:iam::123456789012:user/test"), Result("aws")));
        }

        public Task<GitHelperStatus> InspectGitHelperAsync(string region, bool dryRun, CancellationToken cancellationToken) => Task.FromResult(new GitHelperStatus([], [], []));
        public Task<IReadOnlyList<ProcessResult>> RepairGitHelperAsync(string profile, string region, bool dryRun, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<ProcessResult>> ResetGitHelperAsync(string region, bool dryRun, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<ProcessResult> LoginAsync(string profile, bool dryRun, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<ProcessResult> ConfigureSsoAsync(string profile, bool dryRun, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<ProcessResult> TestRepositoryAsync(string url, string region, bool dryRun, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<ProcessResult>> CloneRepositoryAsync(string url, string region, string localPath, bool dryRun, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class TestProcessRunner : ISafeProcessRunner
    {
        public Task<ProcessResult> RunAsync(ProcessCommand command, bool dryRun, CancellationToken cancellationToken) => Task.FromResult(Result(command.Executable));
    }

    private sealed class ThrowingThenSucceedingProcessRunner : ISafeProcessRunner
    {
        public int AttemptCount { get; private set; }

        public Task<ProcessResult> RunAsync(ProcessCommand command, bool dryRun, CancellationToken cancellationToken)
        {
            AttemptCount++;
            if (AttemptCount == 1) throw new UnauthorizedAccessException("Approved executable is blocked by local policy.");
            return Task.FromResult(Result(command.Executable));
        }
    }

    private sealed class TestDiagnosticsExporter : IDiagnosticsExporter
    {
        public Task<string> ExportAsync(DiagnosticsSnapshot snapshot, string destinationPath, CancellationToken cancellationToken) => Task.FromResult(destinationPath);
    }

    private sealed class TestUserInteractionService : IUserInteractionService
    {
        public Task<bool> ConfirmAsync(string title, string message) => Task.FromResult(true);
        public Task CopyAsync(string text) => Task.CompletedTask;
        public Task<string?> ChooseDiagnosticsPathAsync() => Task.FromResult<string?>(null);
    }

    private sealed class TestPlatformService : IPlatformService
    {
        public Task<ToolStatus> DetectToolAsync(string executable, CancellationToken cancellationToken) => Task.FromResult(new ToolStatus(executable, true, "1"));
        public PlatformInfo GetCurrent() => new(OperatingSystemKind.Windows, "x64");
    }

    private sealed class TestExecutableLocator : IExecutableLocator
    {
        public string? Resolve(string executable) => executable;
    }

    private sealed class TestUserSettingsStore : IUserSettingsStore
    {
        public Task<UserSettings> LoadAsync(CancellationToken cancellationToken) => Task.FromResult(new UserSettings(null, null));
        public Task SaveAsync(UserSettings settings, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task ClearAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private static ProcessResult Result(string executable) => new(new(executable, []), 0, string.Empty, string.Empty, TimeSpan.Zero, false);
}
