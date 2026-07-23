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
}
