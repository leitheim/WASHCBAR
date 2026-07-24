using System.Text.RegularExpressions;
using WASHCBAR.Domain;

namespace WASHCBAR.Application;

public static partial class OutputSanitizer
{
    [GeneratedRegex("(?i)(aws_access_key_id|aws_secret_access_key|aws_session_token|password|authorization)\\s*[:=]\\s*[^\\s]+")]
    private static partial Regex SecretAssignment();
    [GeneratedRegex("(?i)\\b(AKIA|ASIA)[A-Z0-9]{16}\\b")]
    private static partial Regex AccessKey();
    [GeneratedRegex("(?i)(X-Amz-(?:Credential|Signature|Security-Token)=)[^&\\s]+")]
    private static partial Regex SignedUrlValue();
    [GeneratedRegex("(?i)(Bearer\\s+)[A-Za-z0-9._~+/-]+=*")]
    private static partial Regex BearerToken();
    [GeneratedRegex("(?i)(\"(?:AccessKeyId|SecretAccessKey|SessionToken|Password)\"\\s*:\\s*\")[^\"]+")]
    private static partial Regex JsonSecret();

    public static string Sanitize(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        string result = SecretAssignment().Replace(value, "$1=[REDACTED]");
        result = AccessKey().Replace(result, "[REDACTED-AWS-ACCESS-KEY]");
        result = SignedUrlValue().Replace(result, "$1[REDACTED]");
        result = BearerToken().Replace(result, "$1[REDACTED]");
        return JsonSecret().Replace(result, "$1[REDACTED]");
    }
}

public static class AwsProfileParser
{
    public static IReadOnlyList<string> ParseConfig(string content)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        using var reader = new StringReader(content);
        while (reader.ReadLine() is { } line)
        {
            string value = line.Trim();
            if (value.Equals("[default]", StringComparison.OrdinalIgnoreCase)) names.Add("default");
            else if (value.StartsWith("[profile ", StringComparison.OrdinalIgnoreCase) && value.EndsWith(']'))
            {
                string name = value[9..^1].Trim();
                if (IsSafeName(name)) names.Add(name);
            }
        }
        return names.OrderBy(static value => value, StringComparer.Ordinal).ToArray();
    }

    public static bool IsSafeName(string? profile) => !string.IsNullOrWhiteSpace(profile) && profile.Length <= 128 && profile.All(static c => char.IsLetterOrDigit(c) || c is '-' or '_' or '.' or '@');
}

public static partial class CodeCommitUrlValidator
{
    [GeneratedRegex("^https://git-codecommit\\.([a-z0-9-]+)\\.amazonaws\\.com(?:\\.cn)?/v1/repos/[A-Za-z0-9._-]+/?$")]
    private static partial Regex Pattern();
    [GeneratedRegex("^/codesuite/codecommit/repositories/([^/]+)/?(?:setup)?/?$")]
    private static partial Regex ConsolePathPattern();

    public static bool IsValid(string? url, string region) => TryNormalize(url, region, out _);

    public static bool TryNormalize(string? url, string region, out string normalizedUrl)
    {
        normalizedUrl = string.Empty;
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) || uri.Scheme != Uri.UriSchemeHttps) return false;
        Match gitMatch = Pattern().Match(url!);
        if (gitMatch.Success && gitMatch.Groups[1].Value.Equals(region, StringComparison.OrdinalIgnoreCase))
        {
            normalizedUrl = url!;
            return true;
        }

        string expectedConsoleHost = $"{region}.console.aws.amazon.com";
        if (!uri.Host.Equals(expectedConsoleHost, StringComparison.OrdinalIgnoreCase)) return false;
        Match consoleMatch = ConsolePathPattern().Match(uri.AbsolutePath);
        if (!consoleMatch.Success) return false;
        string repositoryName = Uri.UnescapeDataString(consoleMatch.Groups[1].Value);
        if (repositoryName.Length is 0 or > 100 || repositoryName.Any(static character => !(char.IsLetterOrDigit(character) || character is '.' or '_' or '-'))) return false;
        normalizedUrl = $"https://git-codecommit.{region}.amazonaws.com/v1/repos/{repositoryName}";
        return true;
    }
}

public static class LocalRepositoryPathValidator
{
    public static bool TryNormalize(string? value, out string normalizedPath)
    {
        normalizedPath = string.Empty;
        if (string.IsNullOrWhiteSpace(value) || value.Contains("<YourValue>", StringComparison.Ordinal)) return false;
        try
        {
            if (!Path.IsPathFullyQualified(value)) return false;
            string fullPath = Path.GetFullPath(value);
            string root = Path.GetPathRoot(fullPath) ?? string.Empty;
            if (string.Equals(Path.TrimEndingDirectorySeparator(fullPath), Path.TrimEndingDirectorySeparator(root), StringComparison.OrdinalIgnoreCase)) return false;
            normalizedPath = fullPath;
            return true;
        }
        catch (ArgumentException) { return false; }
        catch (NotSupportedException) { return false; }
    }
}

public static partial class CommandFactory
{
    private static readonly string[] GitHelperSettingNames = ["helper", "UseHttpPath", "interactive", "provider"];
    private const string OfficialAppInstallerBundleUrl = "https://aka.ms/getwinget";
    private const string OfficialPowerShellInstallerUrl = "https://aka.ms/powershell-release?tag=stable&os=win&arch=x64";
    private const string OfficialGitInstallerUrl = "https://github.com/git-for-windows/git/releases/latest/download/Git-64-bit.exe";
    private const string OfficialAwsCliInstallerUrl = "https://awscli.amazonaws.com/AWSCLIV2.msi";

    [GeneratedRegex("^[a-z]{2}(?:-gov)?-[a-z]+-\\d$")]
    private static partial Regex RegionPattern();

    public static string CodeCommitHost(string region) => $"https://git-codecommit.{ValidateRegion(region)}.amazonaws.com";
    public static string ExpectedHelper(string profile, string awsExecutable = "aws") => $"!{QuoteForGitShell(awsExecutable)} codecommit credential-helper --profile {ValidateProfile(profile)} $@";
    public static ProcessCommand ToolVersion(string executable) => executable switch
    {
        "git" or "aws" or "pwsh" or "winget" or "brew" or "apt-get" or "dnf" or "pacman" or "zypper" => new(executable, ["--version"]),
        "powershell.exe" => new(executable, ["-NoProfile", "-Command", "$PSVersionTable.PSVersion.ToString()"]),
        _ => throw new ArgumentException("Executable is not approved.", nameof(executable)),
    };
    public static ProcessCommand AwsIdentity(string profile, string region) => new("aws", ["sts", "get-caller-identity", "--profile", ValidateProfile(profile), "--region", ValidateRegion(region), "--output", "json"]);
    public static ProcessCommand AwsSsoLogin(string profile) => new("aws", ["sso", "login", "--profile", ValidateProfile(profile)], true);
    public static ProcessCommand AwsConfigureSso(string profile) => new("aws", ["configure", "sso", "--profile", ValidateProfile(profile)], true);
    public static ProcessCommand InspectGit(string region, string setting) => new("git", ["config", "--global", "--show-origin", "--get-all", $"credential.{CodeCommitHost(region)}.{setting}"]);
    public static ProcessCommand ClearInheritedHelper(string region) => new("git", ["config", "--global", "--replace-all", $"credential.{CodeCommitHost(region)}.helper", string.Empty]);
    public static ProcessCommand RepairHelper(string profile, string region, string awsExecutable = "aws") => new("git", ["config", "--global", "--add", $"credential.{CodeCommitHost(region)}.helper", ExpectedHelper(profile, awsExecutable)]);
    public static ProcessCommand RepairUseHttpPath(string region) => new("git", ["config", "--global", "--replace-all", $"credential.{CodeCommitHost(region)}.UseHttpPath", "true"]);
    public static ProcessCommand RepairInteractive(string region) => new("git", ["config", "--global", "--replace-all", $"credential.{CodeCommitHost(region)}.interactive", "false"]);
    public static ProcessCommand RemoveGcmProvider(string region) => new("git", ["config", "--global", "--unset-all", $"credential.{CodeCommitHost(region)}.provider"]);
    public static IReadOnlyList<ProcessCommand> ResetGitHelper(string region) => GitHelperSettingNames.Select(setting => new ProcessCommand("git", ["config", "--global", "--unset-all", $"credential.{CodeCommitHost(region)}.{setting}"])).ToArray();
    public static ProcessCommand RepositoryTest(string url, string region) => CodeCommitUrlValidator.IsValid(url, region) ? new("git", ["ls-remote", url]) : throw new ArgumentException("Repository URL is not valid for the selected region.", nameof(url));
    public static ProcessCommand CloneRepository(string url, string region, string localPath)
    {
        if (!CodeCommitUrlValidator.IsValid(url, region)) throw new ArgumentException("Repository URL is not valid for the selected region.", nameof(url));
        if (!LocalRepositoryPathValidator.TryNormalize(localPath, out string normalizedPath)) throw new ArgumentException("Local repository path must be an absolute, non-root path without the <YourValue> placeholder.", nameof(localPath));
        return new("git", ["clone", url, normalizedPath]);
    }
    public static ProcessCommand RepositoryStatus(string localPath)
    {
        if (!LocalRepositoryPathValidator.TryNormalize(localPath, out string normalizedPath)) throw new ArgumentException("Local repository path must be an absolute, non-root path without the <YourValue> placeholder.", nameof(localPath));
        return new("git", ["-C", normalizedPath, "status", "--short", "--branch"]);
    }

    public static IReadOnlyList<ProcessCommand> InstallCommands(OperatingSystemKind os, string manager, IEnumerable<string> missing) => missing.Select(tool => (os, manager, tool) switch
    {
        (OperatingSystemKind.Windows, "winget", "pwsh") => new ProcessCommand("winget", ["install", "--id", "Microsoft.PowerShell", "--exact", "--source", "winget"], true),
        (OperatingSystemKind.Windows, "winget", "git") => new("winget", ["install", "--id", "Git.Git", "--exact", "--source", "winget"], true),
        (OperatingSystemKind.Windows, "winget", "aws") => new("winget", ["install", "--id", "Amazon.AWSCLI", "--exact", "--source", "winget"], true),
        (OperatingSystemKind.MacOS, "brew", "pwsh") => new("brew", ["install", "--cask", "powershell"], true),
        (OperatingSystemKind.MacOS, "brew", "git") => new("brew", ["install", "git"], true),
        (OperatingSystemKind.MacOS, "brew", "aws") => new("brew", ["install", "awscli"], true),
        (OperatingSystemKind.Linux, "apt-get", _) => new("apt-get", ["install", tool == "pwsh" ? "powershell" : tool == "aws" ? "awscli" : tool], true),
        (OperatingSystemKind.Linux, "dnf" or "pacman" or "zypper", _) => new(manager, ["install", tool == "pwsh" ? "powershell" : tool == "aws" ? "aws-cli" : tool], true),
        _ => throw new InvalidOperationException($"No approved installation is available for {tool} using {manager}."),
    }).ToArray();

    public static ProcessCommand InstallMicrosoftAppInstaller()
        => PowerShellInstallCommand("Microsoft App Installer", OfficialAppInstallerBundleUrl, "Microsoft.DesktopAppInstaller.msixbundle", "Add-AppxPackage -Path $installer");

    public static IReadOnlyList<ProcessCommand> InstallWindowsPrerequisitesWithoutAppInstaller(IEnumerable<string> missing, string architecture)
    {
        if (!architecture.Equals("X64", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Direct Windows prerequisite installation is currently available only for x64 machines.");
        }

        return missing.Select(tool => tool switch
        {
            "pwsh" => PowerShellInstallCommand("PowerShell", OfficialPowerShellInstallerUrl, "PowerShell.msi", MsiInstallScript()),
            "git" => PowerShellInstallCommand("Git", OfficialGitInstallerUrl, "Git-64-bit.exe", ExeInstallScript()),
            "aws" => PowerShellInstallCommand("AWS CLI", OfficialAwsCliInstallerUrl, "AWSCLIV2.msi", MsiInstallScript()),
            _ => throw new InvalidOperationException($"No direct Windows installation is available for {tool}."),
        }).ToArray();
    }

    private static ProcessCommand PowerShellInstallCommand(string product, string source, string fileName, string installCommand)
    {
        string script = $$"""
            $ErrorActionPreference = 'Stop'
            $installer = Join-Path ([System.IO.Path]::GetTempPath()) '{{fileName}}'
            try {
                Invoke-WebRequest -Uri '{{source}}' -OutFile $installer
                $signature = Get-AuthenticodeSignature -LiteralPath $installer
                if ($signature.Status -ne 'Valid') { throw 'The {{product}} installer signature is not valid.' }
                {{installCommand}}
            }
            finally {
                if (Test-Path -LiteralPath $installer) { Remove-Item -LiteralPath $installer -Force }
            }
            """;
        return new ProcessCommand("powershell.exe", ["-NoProfile", "-NonInteractive", "-Command", script], true);
    }

    private static string MsiInstallScript() => """
        $process = Start-Process -FilePath 'msiexec.exe' -ArgumentList @('/i', $installer, '/qn', '/norestart') -Wait -PassThru
        if ($process.ExitCode -notin @(0, 3010)) { throw "Installer failed with exit code $($process.ExitCode)." }
        """;

    private static string ExeInstallScript() => """
        $process = Start-Process -FilePath $installer -ArgumentList @('/VERYSILENT', '/NORESTART') -Wait -PassThru
        if ($process.ExitCode -ne 0) { throw "Installer failed with exit code $($process.ExitCode)." }
        """;

    private static string ValidateProfile(string value) => AwsProfileParser.IsSafeName(value) ? value : throw new ArgumentException("Invalid AWS profile name.");
    private static string QuoteForGitShell(string executable)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executable);
        if (executable.Any(static character => char.IsControl(character) || character is '\r' or '\n')) throw new ArgumentException("Invalid AWS executable path.");
        string normalized = executable.Replace('\\', '/');
        return normalized == "aws" ? normalized : $"'{normalized.Replace("'", "'\\''", StringComparison.Ordinal)}'";
    }
    private static string ValidateRegion(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        return RegionPattern().IsMatch(value) ? value : throw new ArgumentException("Invalid AWS region.");
    }
}

public static class GitHelperAnalyzer
{
    public static GitHelperStatus Analyze(IEnumerable<string> helperOutput, IEnumerable<string> pathOutput, IEnumerable<string>? interactiveOutput = null) => new(Parse(helperOutput), Parse(pathOutput), Parse(interactiveOutput ?? []));
    private static string[] Parse(IEnumerable<string> lines) => lines.Where(static line => !string.IsNullOrWhiteSpace(line)).Select(static line => line.Contains('\t') ? line[(line.IndexOf('\t') + 1)..].Trim() : line.Trim()).ToArray();
}

public static class ProcessResultClassifier
{
    public static bool SucceededWithWarnings(ProcessResult result) => result.ExitCode == 0 && !string.IsNullOrWhiteSpace(result.StandardError);
}
