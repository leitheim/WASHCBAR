using WASHCBAR.Domain;

namespace WASHCBAR.Application.Tests;

public sealed class FunctionalTests
{
    [Fact] public void SanitizerRedactsAwsSecrets() => Assert.DoesNotContain("AKIA1234567890123456", OutputSanitizer.Sanitize("aws_access_key_id=AKIA1234567890123456"));
    [Fact] public void ProfileParserReadsNamesOnly() => Assert.Equal(["default", "team-dev"], AwsProfileParser.ParseConfig("[default]\nkey=value\n[profile team-dev]\nsso_start_url=https://example"));
    [Theory]
    [InlineData("team-dev", true)] [InlineData("team dev", false)] [InlineData("", false)]
    public void ProfileValidationRejectsUnsafeNames(string profile, bool expected) => Assert.Equal(expected, AwsProfileParser.IsSafeName(profile));
    [Theory]
    [InlineData("https://git-codecommit.us-east-1.amazonaws.com/v1/repos/sample", "us-east-1", true)]
    [InlineData("https://git-codecommit.eu-west-1.amazonaws.com/v1/repos/sample", "us-east-1", false)]
    [InlineData("https://example.com/v1/repos/sample", "us-east-1", false)]
    public void RepositoryUrlMustMatchRegion(string url, string region, bool expected) => Assert.Equal(expected, CodeCommitUrlValidator.IsValid(url, region));
    [Fact]
    public void CloneCommandUsesStructuredRepositoryAndDestinationArguments()
    {
        string destination = Path.Combine(Path.GetTempPath(), "washcbar-clone-test");
        ProcessCommand command = CommandFactory.CloneRepository("https://git-codecommit.us-east-1.amazonaws.com/v1/repos/sample", "us-east-1", destination);

        Assert.Equal("git", command.Executable);
        Assert.Equal(["clone", "https://git-codecommit.us-east-1.amazonaws.com/v1/repos/sample", Path.GetFullPath(destination)], command.Arguments);
    }
    [Fact]
    public void CloneCommandRejectsRootDestination() => Assert.Throws<ArgumentException>(() => CommandFactory.CloneRepository("https://git-codecommit.us-east-1.amazonaws.com/v1/repos/sample", "us-east-1", Path.GetPathRoot(Path.GetTempPath())!));
    [Fact] public void LocalRepositoryPathRejectsUnreplacedTemplate() => Assert.False(LocalRepositoryPathValidator.TryNormalize(@"C:\git\<YourValue>", out _));
    [Fact]
    public async Task SuccessfulCloneIsFollowedByRepositoryStatus()
    {
        var runner = new RecordingProcessRunner();
        string destination = Path.Combine(Path.GetTempPath(), "washcbar-clone-workflow-test");
        var workflow = new EnvironmentWorkflow(null!, null!, runner, null!);

        IReadOnlyList<ProcessResult> results = await workflow.CloneRepositoryAsync("https://git-codecommit.us-east-1.amazonaws.com/v1/repos/sample", "us-east-1", destination, false, CancellationToken.None);

        Assert.Equal(2, results.Count);
        Assert.Equal("clone", runner.Commands[0].Arguments[0]);
        Assert.Equal(["-C", Path.GetFullPath(destination), "status", "--short", "--branch"], runner.Commands[1].Arguments);
    }
    [Fact]
    public void ConsoleRepositoryUrlIsConvertedToGitEndpoint()
    {
        bool valid = CodeCommitUrlValidator.TryNormalize("https://us-east-1.console.aws.amazon.com/codesuite/codecommit/repositories/bleitheim/setup?region=us-east-1", "us-east-1", out string result);
        Assert.True(valid);
        Assert.Equal("https://git-codecommit.us-east-1.amazonaws.com/v1/repos/bleitheim", result);
    }
    [Fact] public void ConsoleRepositoryUrlForAnotherRegionIsRejected() => Assert.False(CodeCommitUrlValidator.TryNormalize("https://eu-west-1.console.aws.amazon.com/codesuite/codecommit/repositories/repo/setup?region=eu-west-1", "us-east-1", out _));
    [Fact] public void HelperAnalyzerDetectsDuplicates() => Assert.True(GitHelperAnalyzer.Analyze(["file:a\tfirst", "file:b\tsecond"], ["file:a\ttrue"]).HasDuplicates);
    [Fact] public void RepairCommandPreservesLiteralDollarAt() => Assert.Equal("!aws codecommit credential-helper --profile dev $@", CommandFactory.RepairHelper("dev", "us-east-1").Arguments[^1]);
    [Fact] public void RepairClearsInheritedHelperBeforeAddingAwsHelper() => Assert.Equal(["config", "--global", "--replace-all", "credential.https://git-codecommit.us-east-1.amazonaws.com.helper", string.Empty], CommandFactory.ClearInheritedHelper("us-east-1").Arguments);
    [Fact] public void EmptyHelperResetAndAwsHelperAreConfigured() => Assert.True(new GitHelperStatus([string.Empty, "!aws codecommit credential-helper --profile dev $@"], ["true"], ["false"]).IsConfigured("!aws codecommit credential-helper --profile dev $@"));
    [Fact] public void HelperUsesQuotedAbsoluteAwsPathForGitShell() => Assert.Equal("!'C:/Program Files/Amazon/AWSCLIV2/aws.exe' codecommit credential-helper --profile dev $@", CommandFactory.ExpectedHelper("dev", @"C:\Program Files\Amazon\AWSCLIV2\aws.exe"));
    [Fact] public void GitConfigurationKeyDoesNotContainShellQuotes() => Assert.Equal("credential.https://git-codecommit.us-east-1.amazonaws.com.helper", CommandFactory.RepairHelper("dev", "us-east-1").Arguments[^2]);
    [Fact] public void GitInspectionKeyDoesNotContainShellQuotes() => Assert.Equal("credential.https://git-codecommit.us-east-1.amazonaws.com.UseHttpPath", CommandFactory.InspectGit("us-east-1", "UseHttpPath").Arguments[^1]);
    [Fact] public void RepairDisablesGcmInteractionForCodeCommitHostOnly() => Assert.Equal(["config", "--global", "--replace-all", "credential.https://git-codecommit.us-east-1.amazonaws.com.interactive", "false"], CommandFactory.RepairInteractive("us-east-1").Arguments);
    [Fact] public void RepairRemovesOnlyCodeCommitGcmProviderOverride() => Assert.Equal(["config", "--global", "--unset-all", "credential.https://git-codecommit.us-east-1.amazonaws.com.provider"], CommandFactory.RemoveGcmProvider("us-east-1").Arguments);
    [Fact] public void ResetRemovesOnlyTheSelectedCodeCommitHostSettings() => Assert.All(CommandFactory.ResetGitHelper("us-east-1"), command => Assert.StartsWith("credential.https://git-codecommit.us-east-1.amazonaws.com.", command.Arguments[^1]));
    [Fact] public void SuccessfulGitResultWithStderrIsClassifiedAsWarning() => Assert.True(ProcessResultClassifier.SucceededWithWarnings(new(new("git", ["ls-remote", "url"]), 0, string.Empty, "GCM store warning", TimeSpan.Zero, false)));
    [Fact] public void FailedGitResultIsNotClassifiedAsWarning() => Assert.False(ProcessResultClassifier.SucceededWithWarnings(new(new("git", ["ls-remote", "url"]), 128, string.Empty, "fatal", TimeSpan.Zero, false)));
    [Fact] public void ConfigureSsoUsesNamedProfileAndVisibleAwsWizard() { ProcessCommand command = CommandFactory.AwsConfigureSso("kiro-dev"); Assert.Equal(["configure", "sso", "--profile", "kiro-dev"], command.Arguments); Assert.True(command.Visible); }
    [Fact] public void PackageManagerUsesDocumentedLinuxPreference() => Assert.Equal("apt-get", PackageManagerSelector.Select(OperatingSystemKind.Linux, [new("dnf", true, null), new("apt-get", true, null)]));
    [Fact] public void WindowsInstallCommandIsStructured() => Assert.Equal(["install", "--id", "Git.Git", "--exact", "--source", "winget"], CommandFactory.InstallCommands(OperatingSystemKind.Windows, "winget", ["git"])[0].Arguments);
    [Fact]
    public void Windows11AppInstallerUsesOfficialMicrosoftSource()
    {
        ProcessCommand command = CommandFactory.InstallMicrosoftAppInstaller();

        Assert.Equal("powershell.exe", command.Executable);
        Assert.Contains("https://aka.ms/getwinget", command.Arguments[^1], StringComparison.Ordinal);
        Assert.Contains("Get-AuthenticodeSignature", command.Arguments[^1], StringComparison.Ordinal);
        Assert.Contains("Add-AppxPackage", command.Arguments[^1], StringComparison.Ordinal);
    }
    [Fact]
    public void WindowsFallbackCanInstallEachPrerequisiteWithoutAppInstaller()
    {
        IReadOnlyList<ProcessCommand> commands = CommandFactory.InstallWindowsPrerequisitesWithoutAppInstaller(["pwsh", "git", "aws"], "X64");

        Assert.Equal(3, commands.Count);
        Assert.All(commands, command => Assert.Equal("powershell.exe", command.Executable));
        Assert.Contains("https://aka.ms/powershell-release?tag=stable&os=win&arch=x64", commands[0].Arguments[^1], StringComparison.Ordinal);
        Assert.Contains("https://github.com/git-for-windows/git/releases/latest/download/Git-64-bit.exe", commands[1].Arguments[^1], StringComparison.Ordinal);
        Assert.Contains("https://awscli.amazonaws.com/AWSCLIV2.msi", commands[2].Arguments[^1], StringComparison.Ordinal);
    }
    [Fact] public void WindowsFallbackRejectsUnsupportedArchitecture() => Assert.Throws<InvalidOperationException>(() => CommandFactory.InstallWindowsPrerequisitesWithoutAppInstaller(["git"], "Arm64"));

    private sealed class RecordingProcessRunner : ISafeProcessRunner
    {
        public List<ProcessCommand> Commands { get; } = [];
        public Task<ProcessResult> RunAsync(ProcessCommand command, bool dryRun, CancellationToken cancellationToken)
        {
            Commands.Add(command);
            return Task.FromResult(new ProcessResult(command, 0, string.Empty, string.Empty, TimeSpan.Zero, dryRun));
        }
    }
}
