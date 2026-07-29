using System.Collections.ObjectModel;
using System.Globalization;
using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WASHCBAR.Application;
using WASHCBAR.Domain;

namespace WASHCBAR.App.ViewModels;

public interface IUserInteractionService
{
    Task<bool> ConfirmAsync(string title, string message);
    Task CopyAsync(string text);
    Task<string?> ChooseDiagnosticsPathAsync();
}

public sealed partial class MainWindowViewModel(IEnvironmentWorkflow workflow, ISafeProcessRunner runner, IDiagnosticsExporter exporter, IUserInteractionService interaction, IPlatformService platform, IExecutableLocator executableLocator, ApplicationOptions options, IUserSettingsStore userSettingsStore, UserSettings userSettings) : ObservableObject
{
    private static readonly string[] PrerequisiteNames = ["pwsh", "git", "aws"];
    public const string DefaultSsoStartUrl = "https://<YourValue>.awsapps.com/start/";
    public const string RepositoryUrlPlaceholder = "https://git-codecommit.us-east-1.amazonaws.com/v1/repos/<YourValue>";
    private PreflightSnapshot? snapshot;
    private AwsIdentity? identity;
    private GitHelperStatus? helper;
    public IReadOnlyList<string> Regions { get; } = ["us-east-1", "us-east-2", "us-west-1", "us-west-2", "eu-central-1", "eu-west-1", "eu-west-2", "ap-southeast-1", "ap-southeast-2"];
    public ObservableCollection<string> Profiles { get; } = [];
    public ObservableCollection<StatusItem> StatusItems { get; } = new(CreateInitialStatusItems());
    public string PlatformDescription { get; } = $"{platform.GetCurrent().OperatingSystem} / {platform.GetCurrent().Architecture}";
    public string OverallStatusColor => OverallStatus switch
    {
        "Ready" => "#1F6F43",
        "Attention Required" => "#B46900",
        "Error" => "#9B1C1C",
        "Setup In Progress" => "#8A5A00",
        _ => "#3E4C59",
    };
    [ObservableProperty] private string selectedRegion = "us-east-1";
    [ObservableProperty] private string? selectedProfile;
    [ObservableProperty] private string ssoStartUrl = userSettings.LastSsoStartUrl ?? options.DefaultSsoStartUrl ?? DefaultSsoStartUrl;
    [ObservableProperty] private string repositoryUrl = userSettings.LastRepositoryUrl ?? RepositoryUrlPlaceholder;
    [ObservableProperty] private string localRepositoryPath = DefaultLocalRepositoryPath(platform.GetCurrent().OperatingSystem);
    [ObservableProperty] private bool dryRun;
    [ObservableProperty] private string overallStatus = "Not checked";
    [ObservableProperty] private string output = "Run a pre-flight check to begin.";
    [ObservableProperty] private bool isBusy;

    [RelayCommand] private async Task RunPreflightAsync() => await RunBusyAsync(async token =>
    {
        snapshot = await workflow.PreflightAsync(token);
        RefreshProfiles(snapshot.Profiles);
        SetStatus("Package manager", snapshot.PackageManager is null ? CheckState.Attention : CheckState.Ready, snapshot.PackageManager ?? ManualManagerGuidance(snapshot.Platform.OperatingSystem));
        SetAppInstallerStatus(snapshot);
        if (snapshot.Platform.OperatingSystem == OperatingSystemKind.Windows && snapshot.PackageManager is null) AppendMessage(MicrosoftAppInstallerMissingExplanation());
        SetTool("PowerShell 7", "pwsh"); SetTool("Git", "git"); SetTool("AWS CLI", "aws"); SetStatus("AWS profile", Profiles.Count > 0 ? CheckState.Ready : CheckState.Attention, Profiles.Count > 0 ? $"{Profiles.Count} profile(s) found" : "No profiles found in ~/.aws/config");
        OverallStatus = StatusItems.Any(item => item.State is CheckState.Error or CheckState.Attention) ? "Attention Required" : "Ready"; AppendMessage("Pre-flight inspection completed. No state was changed.");
    });

    [RelayCommand] private async Task InstallMissingAsync()
    {
        if (snapshot is null) { AppendMessage("Run a pre-flight check before installing prerequisites."); return; }
        PreflightSnapshot current = snapshot;
        string[] missing = PrerequisiteNames.Where(name => !current.Tools.TryGetValue(name, out ToolStatus? status) || !status.IsAvailable).ToArray();
        bool appInstallerMissing = current.Platform.OperatingSystem == OperatingSystemKind.Windows && current.PackageManager is null;
        if (missing.Length == 0 && !appInstallerMissing) { AppendMessage("All prerequisites are already installed."); return; }

        var commands = new List<ProcessCommand>();
        try
        {
            if (current.Platform.OperatingSystem == OperatingSystemKind.Windows)
            {
                if (appInstallerMissing && current.Platform.IsWindows11) commands.Add(CommandFactory.InstallMicrosoftAppInstaller());
                if (missing.Length > 0)
                {
                    if (current.PackageManager is null)
                    {
                        try { commands.AddRange(CommandFactory.InstallWindowsPrerequisitesWithoutAppInstaller(missing, current.Platform.Architecture)); }
                        catch (InvalidOperationException exception) when (commands.Count > 0) { AppendMessage(exception.Message); }
                    }
                    else commands.AddRange(CommandFactory.InstallCommands(current.Platform.OperatingSystem, current.PackageManager, missing));
                }
            }
            else if (current.PackageManager is not null)
            {
                commands.AddRange(CommandFactory.InstallCommands(current.Platform.OperatingSystem, current.PackageManager, missing));
            }
            else
            {
                AppendMessage("No supported package manager is available. " + ManualManagerGuidance(current.Platform.OperatingSystem));
                return;
            }
        }
        catch (InvalidOperationException exception)
        {
            SetStatus(current.Platform.OperatingSystem == OperatingSystemKind.Windows ? "Microsoft App Installer" : "Package manager", CheckState.Attention, exception.Message);
            AppendMessage(exception.Message);
            return;
        }

        if (commands.Count == 0) { AppendMessage("No approved installation is available for the detected machine."); return; }
        if (!DryRun && !await interaction.ConfirmAsync("Install prerequisites", "This installs Microsoft App Installer when needed and may install missing PowerShell, Git, and AWS CLI components. Continue?")) return;
        bool appInstallerFailed = false;
        await RunBusyAsync(async token =>
        {
            for (int index = 0; index < commands.Count; index++)
            {
                ProcessCommand command = commands[index];
                ProcessResult result;
                try { result = await runner.RunAsync(command, DryRun, token); }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    result = new(command, null, string.Empty, OutputSanitizer.Sanitize(exception.Message), TimeSpan.Zero, false);
                }
                Append(result);
                appInstallerFailed |= index == 0 && appInstallerMissing && !result.WasDryRun && result.ExitCode != 0;
            }
        });
        if (!DryRun)
        {
            await RunPreflightAsync();
            if (appInstallerFailed) SetStatus("Microsoft App Installer", CheckState.Error, "Official App Installer installation failed; direct prerequisite installation was attempted.");
        }
    }

    [RelayCommand] private async Task ValidateIdentityAsync() => await WithProfileAsync(async (profile, token) => { (identity, ProcessResult result) = await workflow.ValidateIdentityAsync(profile, SelectedRegion, DryRun, token); Append(result); CheckState state = GetValidationState(identity is not null, result); SetStatus("AWS identity", state, identity?.Arn ?? "Identity not validated"); SetStatus("AWS SSO session", state, identity is null ? "Login may be missing or expired" : "Session valid"); });
    [RelayCommand] private async Task ConfigureSsoProfileAsync()
    {
        if (!AwsProfileParser.IsSafeName(SelectedProfile)) { AppendMessage("Enter a profile name containing only letters, numbers, hyphens, underscores, periods, or @."); return; }
        if (!Uri.TryCreate(SsoStartUrl, UriKind.Absolute, out Uri? startUri) || startUri.Scheme != Uri.UriSchemeHttps) { AppendMessage("Enter a valid HTTPS IAM Identity Center Start URL."); return; }
        if (!DryRun && !await interaction.ConfirmAsync("Create AWS SSO profile", $"AWS CLI will update its shared config for profile '{SelectedProfile}'. Continue?")) return;
        await RunBusyAsync(async token =>
        {
            AppendMessage($"AWS CLI SSO setup values:{Environment.NewLine}Session name: {SelectedProfile}{Environment.NewLine}Start URL: {SsoStartUrl}{Environment.NewLine}SSO region: {SelectedRegion}{Environment.NewLine}Registration scopes: sso:account:access");
            if (!string.IsNullOrWhiteSpace(options.SsoSetupGuidance)) AppendMessage(options.SsoSetupGuidance);
            ProcessResult result = await workflow.ConfigureSsoAsync(SelectedProfile!, DryRun, token); Append(result);
            if (!DryRun && result.ExitCode == 0 && !Profiles.Contains(SelectedProfile!)) Profiles.Add(SelectedProfile!);
            SetStatus("AWS profile", GetCommandState(result), result.ExitCode == 0 ? $"Profile '{SelectedProfile}' configured" : "SSO profile setup did not complete");
        });
    }
    [RelayCommand] private async Task LoginAsync() => await WithProfileAsync(async (profile, token) => { if (!DryRun && !await interaction.ConfirmAsync("AWS SSO login", "Open AWS CLI SSO login in a visible window?")) return; Append(await workflow.LoginAsync(profile, DryRun, token)); if (!DryRun) { (identity, ProcessResult validation) = await workflow.ValidateIdentityAsync(profile, SelectedRegion, false, token); Append(validation); SetStatus("AWS SSO session", GetValidationState(identity is not null, validation), identity is null ? "Login did not validate" : "Session valid"); } });
    [RelayCommand] private async Task InspectHelperAsync() => await RunBusyAsync(async token => { helper = await workflow.InspectGitHelperAsync(SelectedRegion, DryRun, token); string? awsPath = executableLocator.Resolve("aws"); string expected = SelectedProfile is null || awsPath is null ? string.Empty : CommandFactory.ExpectedHelper(SelectedProfile, awsPath); SetStatus("CodeCommit Git helper", helper.IsConfigured(expected) ? CheckState.Ready : CheckState.Attention, helper.HasDuplicates ? "Duplicate host-specific values detected" : "Configuration needs repair"); AppendMessage("CodeCommit helper inspection completed."); });
    [RelayCommand] private async Task RepairHelperAsync() => await WithProfileAsync(async (profile, token) => { if (!DryRun && !await interaction.ConfirmAsync("Repair Git configuration", "Replace only this region's host-specific CodeCommit helper values?")) return; foreach (ProcessResult result in await workflow.RepairGitHelperAsync(profile, SelectedRegion, DryRun, token)) Append(result); if (!DryRun) { helper = await workflow.InspectGitHelperAsync(SelectedRegion, false, token); string? awsPath = executableLocator.Resolve("aws"); SetStatus("CodeCommit Git helper", awsPath is not null && helper.IsConfigured(CommandFactory.ExpectedHelper(profile, awsPath)) ? CheckState.Ready : CheckState.Attention, helper.HasDuplicates ? "Duplicate values remain" : "Configuration verified"); } if (snapshot?.Platform.OperatingSystem == OperatingSystemKind.Windows) AppendMessage("Git Credential Manager interaction is disabled only for this CodeCommit host."); });
    [RelayCommand] private async Task TestRepositoryAsync()
    {
        if (!CodeCommitUrlValidator.TryNormalize(RepositoryUrl, SelectedRegion, out string gitUrl))
        {
            AppendMessage("Enter either a CodeCommit Git HTTPS URL or an AWS Console CodeCommit repository URL matching the selected region.");
            return;
        }

        if (!DryRun && !await interaction.ConfirmAsync("Test repository access", $"Run the read-only command git ls-remote against {gitUrl}?")) return;
        await RunBusyAsync(async token =>
        {
            AppendMessage($"Using CodeCommit Git endpoint: {gitUrl}");
            ProcessResult result = await workflow.TestRepositoryAsync(gitUrl, SelectedRegion, DryRun, token);
            Append(result);
            SetStatus("Optional repository access", GetCommandState(result), result.ExitCode == 0 ? "Read-only access succeeded" : "Access failed; verify SSO, permissions, region, repository, and helpers");
        });
    }
    [RelayCommand] private async Task CloneRepositoryAsync()
    {
        if (!CodeCommitUrlValidator.TryNormalize(RepositoryUrl, SelectedRegion, out string gitUrl))
        {
            AppendMessage("Enter a CodeCommit repository URL matching the selected region before cloning.");
            return;
        }
        if (!LocalRepositoryPathValidator.TryNormalize(LocalRepositoryPath, out string localPath))
        {
            AppendMessage("Enter an absolute local repository path and replace <YourValue> before cloning.");
            return;
        }
        if (!DryRun && !await interaction.ConfirmAsync("Clone repository", $"Clone {gitUrl} into {localPath} and then run git status? This creates or updates files in that local path.")) return;
        await RunBusyAsync(async token =>
        {
            IReadOnlyList<ProcessResult> results = await workflow.CloneRepositoryAsync(gitUrl, SelectedRegion, localPath, DryRun, token);
            foreach (ProcessResult result in results) Append(result);
            ProcessResult clone = results[0];
            SetStatus("Repository clone", GetCommandState(clone), clone.ExitCode == 0 ? "Clone completed" : "Clone did not complete");
            if (results.Count > 1)
            {
                ProcessResult status = results[1];
                SetStatus("Local repository status", GetCommandState(status), status.ExitCode == 0 ? "git status completed after clone" : "git status failed after clone");
            }
            else if (DryRun)
            {
                SetStatus("Local repository status", CheckState.NotChecked, "Dry run; git status was not started");
            }
        });
    }
    [RelayCommand] private async Task SaveSettingsAsync()
    {
        if (!await interaction.ConfirmAsync("Save local settings", "Save the current IAM Identity Center Start URL and repository URL to per-user application data?")) return;
        await RunBusyAsync(async token =>
        {
            await userSettingsStore.SaveAsync(new(RepositoryUrl, SsoStartUrl), token);
            AppendMessage("Local settings saved.");
        });
    }
    [RelayCommand] private void ResetView()
    {
        snapshot = null;
        identity = null;
        helper = null;
        Profiles.Clear();
        SelectedProfile = null;
        StatusItems.Clear();
        foreach (StatusItem status in CreateInitialStatusItems()) StatusItems.Add(status);
        OverallStatus = "Not checked";
        Output = "Run a pre-flight check to begin.";
    }
    [RelayCommand] private async Task ResetManagedSettingsAsync()
    {
        if (!DryRun && !await interaction.ConfirmAsync("Reset managed settings", "Delete WASHCBAR's saved local settings and remove only this region's host-specific CodeCommit Git helper settings? AWS profiles, SSO sessions, and installed tools will not be changed.")) return;
        await RunBusyAsync(async token =>
        {
            foreach (ProcessResult result in await workflow.ResetGitHelperAsync(SelectedRegion, DryRun, token)) Append(result);
            if (!DryRun)
            {
                await userSettingsStore.ClearAsync(token);
                RepositoryUrl = RepositoryUrlPlaceholder;
                SsoStartUrl = options.DefaultSsoStartUrl ?? DefaultSsoStartUrl;
            }
            helper = null;
            SetStatus("CodeCommit Git helper", CheckState.Attention, DryRun ? "Dry run; no settings were reset" : "Managed host-specific settings cleared");
            AppendMessage(DryRun ? "Dry-run reset completed; no local settings were deleted." : "Managed local settings were cleared.");
        });
    }
    [RelayCommand] private async Task VerifySetupAsync() { await RunPreflightAsync(); if (SelectedProfile is not null) { await ValidateIdentityAsync(); await InspectHelperAsync(); } }
    [RelayCommand] private async Task CopyCommandsAsync() => await interaction.CopyAsync(Output);
    [RelayCommand] private async Task ExportDiagnosticsAsync() { string? path = await interaction.ChooseDiagnosticsPathAsync(); if (path is null) return; var data = new DiagnosticsSnapshot(Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "unknown", snapshot?.Platform ?? new(OperatingSystemKind.Unknown, PlatformDescription), snapshot?.PackageManager, snapshot?.Tools.ToDictionary(item => item.Key, item => item.Value.Version) ?? new Dictionary<string, string?>(), SelectedProfile, SelectedRegion, identity, helper, ["Repository URL and raw process output are intentionally omitted."]); await exporter.ExportAsync(data, path, CancellationToken.None); AppendMessage($"Sanitized diagnostics exported to {path}"); }

    partial void OnOverallStatusChanged(string value) => OnPropertyChanged(nameof(OverallStatusColor));

    private static CheckState GetCommandState(ProcessResult result) => result.WasDryRun ? CheckState.NotChecked : result.ExitCode == 0 ? CheckState.Ready : CheckState.Error;
    private static CheckState GetValidationState(bool hasValidIdentity, ProcessResult result) => result.WasDryRun ? CheckState.NotChecked : hasValidIdentity ? CheckState.Ready : result.ExitCode == 0 ? CheckState.Attention : CheckState.Error;
    private static StatusItem[] CreateInitialStatusItems() =>
    [
        new("Package manager", CheckState.NotChecked, "Not checked"),
        new("Microsoft App Installer", CheckState.NotChecked, "Not checked"),
        new("PowerShell 7", CheckState.NotChecked, "Not checked"),
        new("Git", CheckState.NotChecked, "Not checked"),
        new("AWS CLI", CheckState.NotChecked, "Not checked"),
        new("AWS profile", CheckState.NotChecked, "Not checked"),
        new("AWS identity", CheckState.NotChecked, "Not checked"),
        new("AWS SSO session", CheckState.NotChecked, "Not checked"),
        new("CodeCommit Git helper", CheckState.NotChecked, "Not checked"),
        new("Optional repository access", CheckState.Skipped, "Optional"),
        new("Repository clone", CheckState.Skipped, "Optional; not run"),
        new("Local repository status", CheckState.Skipped, "Optional; checked after clone"),
    ];

    private async Task WithProfileAsync(Func<string, CancellationToken, Task> operation) { if (!AwsProfileParser.IsSafeName(SelectedProfile)) { AppendMessage("Select a valid AWS profile first."); return; } await RunBusyAsync(token => operation(SelectedProfile!, token)); }
    private void RefreshProfiles(IReadOnlyList<string> discoveredProfiles)
    {
        string? userSelectedProfile = SelectedProfile;
        Profiles.Clear();
        foreach (string profile in discoveredProfiles) Profiles.Add(profile);
        SelectedProfile = userSelectedProfile ?? Profiles.FirstOrDefault();
    }
    private async Task RunBusyAsync(Func<CancellationToken, Task> operation) { if (IsBusy) return; string previousStatus = OverallStatus; IsBusy = true; OverallStatus = "Setup In Progress"; try { await operation(CancellationToken.None); } catch (Exception ex) { OverallStatus = "Error"; AppendMessage(OutputSanitizer.Sanitize(ex.Message)); } finally { IsBusy = false; if (OverallStatus == "Setup In Progress") OverallStatus = previousStatus; } }
    private void SetTool(string label, string name) { ToolStatus status = snapshot!.Tools[name]; SetStatus(label, status.IsAvailable ? CheckState.Ready : CheckState.Attention, status.Version ?? "Missing"); }
    private void SetAppInstallerStatus(PreflightSnapshot current)
    {
        if (current.Platform.OperatingSystem != OperatingSystemKind.Windows)
        {
            SetStatus("Microsoft App Installer", CheckState.Skipped, "Windows 11 only");
            return;
        }

        ToolStatus winget = current.Tools["winget"];
        string detail = winget.IsAvailable ? winget.Version ?? "Available through winget" : current.Platform.IsWindows11
            ? "Missing; the installation button uses the official Microsoft package."
            : "Missing; direct prerequisite installers remain available.";
        SetStatus("Microsoft App Installer", winget.IsAvailable ? CheckState.Ready : CheckState.Attention, detail);
    }
    private void SetStatus(string name, CheckState state, string detail) { int index = StatusItems.ToList().FindIndex(item => item.Name == name); if (index >= 0) StatusItems[index] = new(name, state, OutputSanitizer.Sanitize(detail)); UpdateOverallStatus(); }
    private void UpdateOverallStatus()
    {
        OverallStatus = StatusItems.Any(static item => item.State == CheckState.Error) ? "Error"
            : StatusItems.Any(static item => item.State == CheckState.Attention) ? "Attention Required"
            : StatusItems.Any(static item => item.State == CheckState.Ready) ? "Ready"
            : "Not checked";
    }
    private void Append(ProcessResult result) { string args = string.Join(' ', result.Command.Arguments.Select(value => value.Any(char.IsWhiteSpace) ? $"\"{value}\"" : value)); string outcome = ProcessResultClassifier.SucceededWithWarnings(result) ? "succeeded with non-fatal helper warnings" : $"exit {result.ExitCode?.ToString(CultureInfo.InvariantCulture) ?? "not started"}"; string summary = result.WasDryRun ? "DRY RUN" : $"{outcome}, {result.Duration.TotalSeconds.ToString("F1", CultureInfo.InvariantCulture)}s"; Output += $"{Environment.NewLine}> {result.Command.Executable} {args}{Environment.NewLine}[{summary}]{Environment.NewLine}{result.StandardOutput}{result.StandardError}"; }
    private void AppendMessage(string message) => Output += $"{Environment.NewLine}[{DateTimeOffset.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture)}] {message}";
    private static string DefaultLocalRepositoryPath(OperatingSystemKind operatingSystem) => operatingSystem == OperatingSystemKind.Windows
        ? @"C:\git\<YourValue>"
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Repos", "<YourValue>");
    private static string MicrosoftAppInstallerMissingExplanation() => "Microsoft App Installer (winget) is unavailable. This is common on Windows Sandbox, Windows Server, or older/customized enterprise and VM images where App Installer is absent or blocked. On supported Windows 11, Install Missing Prerequisites can install the official package; supported x64 tools can also use direct official installers.";
    private static string ManualManagerGuidance(OperatingSystemKind os) => os switch { OperatingSystemKind.Windows => "Microsoft App Installer is missing; WASHCBAR can use direct official installers for supported x64 prerequisites.", OperatingSystemKind.MacOS => "Install Homebrew manually from its official site.", OperatingSystemKind.Linux => "No supported package manager detected.", _ => "Unsupported operating system." };
}
