namespace WASHCBAR.Domain;

public enum OperatingSystemKind { Windows, MacOS, Linux, Unknown }
public enum OverallStatus { Ready, AttentionRequired, Error, SetupInProgress }
public enum CheckState { NotChecked, Ready, Attention, Error, Skipped }

public sealed record PlatformInfo(OperatingSystemKind OperatingSystem, string Architecture, bool IsWindows11 = false);
public sealed record StatusItem(string Name, CheckState State, string Detail);
public sealed record ToolStatus(string Name, bool IsAvailable, string? Version);
public sealed record AwsIdentity(string AccountId, string Arn);
public sealed record GitHelperStatus(IReadOnlyList<string> Helpers, IReadOnlyList<string> UseHttpPathValues, IReadOnlyList<string> InteractiveValues)
{
    public bool HasDuplicates => Helpers.Count(static value => !string.IsNullOrEmpty(value)) > 1 || Helpers.Count(static value => string.IsNullOrEmpty(value)) > 1 || UseHttpPathValues.Count > 1 || InteractiveValues.Count > 1;
    public bool IsConfigured(string expectedHelper) => Helpers.Count == 2 && Helpers[0].Length == 0 && Helpers[1] == expectedHelper && UseHttpPathValues.Count == 1 && string.Equals(UseHttpPathValues[0], "true", StringComparison.OrdinalIgnoreCase) && InteractiveValues.Count == 1 && string.Equals(InteractiveValues[0], "false", StringComparison.OrdinalIgnoreCase);
}

public sealed record ProcessCommand(string Executable, IReadOnlyList<string> Arguments, bool Visible = false);
public sealed record ProcessResult(ProcessCommand Command, int? ExitCode, string StandardOutput, string StandardError, TimeSpan Duration, bool WasDryRun, bool WasCancelled = false);
