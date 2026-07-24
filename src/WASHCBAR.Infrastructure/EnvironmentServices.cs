using System.Runtime.InteropServices;
using System.Text.Json;
using WASHCBAR.Application;
using WASHCBAR.Domain;

namespace WASHCBAR.Infrastructure;

public sealed class PlatformService(ISafeProcessRunner processRunner) : IPlatformService
{
    public PlatformInfo GetCurrent() => new(
        OperatingSystem.IsWindows() ? OperatingSystemKind.Windows : OperatingSystem.IsMacOS() ? OperatingSystemKind.MacOS : OperatingSystem.IsLinux() ? OperatingSystemKind.Linux : OperatingSystemKind.Unknown,
        RuntimeInformation.OSArchitecture.ToString(),
        OperatingSystem.IsWindows() && OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000));

    public async Task<ToolStatus> DetectToolAsync(string executable, CancellationToken cancellationToken)
    {
        ProcessResult result = await processRunner.RunAsync(CommandFactory.ToolVersion(executable), false, cancellationToken).ConfigureAwait(false);
        string version = string.Join(' ', new[] { result.StandardOutput, result.StandardError }.Where(static value => !string.IsNullOrWhiteSpace(value))).Trim();
        return new(executable, result.ExitCode == 0, version.Length == 0 ? null : version.Split('\n')[0].Trim());
    }
}

public sealed class AwsProfileSource : IAwsProfileSource
{
    public async Task<IReadOnlyList<string>> GetProfileNamesAsync(CancellationToken cancellationToken)
    {
        string? home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (string.IsNullOrWhiteSpace(home)) return [];
        string path = Path.Combine(home, ".aws", "config");
        if (!File.Exists(path)) return [];
        string content = await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
        return AwsProfileParser.ParseConfig(content);
    }
}

public sealed class DiagnosticsExporter : IDiagnosticsExporter
{
    private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = true };

    public async Task<string> ExportAsync(DiagnosticsSnapshot snapshot, string destinationPath, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);
        string json = JsonSerializer.Serialize(snapshot, SerializerOptions);
        await File.WriteAllTextAsync(destinationPath, OutputSanitizer.Sanitize(json), cancellationToken).ConfigureAwait(false);
        return destinationPath;
    }
}
