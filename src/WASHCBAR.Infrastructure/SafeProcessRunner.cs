using System.Diagnostics;
using System.Text;
using WASHCBAR.Application;
using WASHCBAR.Domain;

namespace WASHCBAR.Infrastructure;

public sealed class SafeProcessRunner : ISafeProcessRunner
{
    private const int MaximumOutputCharacters = 128 * 1024;
    private static readonly HashSet<string> Approved = new(StringComparer.OrdinalIgnoreCase)
    {
        "git", "git.exe", "aws", "aws.exe", "pwsh", "pwsh.exe", "powershell", "powershell.exe",
        "winget", "winget.exe", "brew", "apt-get", "dnf", "pacman", "zypper",
    };

    public async Task<ProcessResult> RunAsync(ProcessCommand command, bool dryRun, CancellationToken cancellationToken)
    {
        string executableName = Path.GetFileName(command.Executable);
        if (!Approved.Contains(executableName)) throw new InvalidOperationException("The requested executable is not approved.");
        if (dryRun) return new(command, null, string.Empty, string.Empty, TimeSpan.Zero, true);

        string? resolvedExecutable = ResolveExecutable(command.Executable);
        if (resolvedExecutable is null)
        {
            return new(command, null, string.Empty, $"Approved executable '{executableName}' was not found. Restart the application after installation or add its installation directory to PATH.", TimeSpan.Zero, false);
        }

        var startInfo = new ProcessStartInfo { FileName = resolvedExecutable, UseShellExecute = command.Visible };
        foreach (string argument in command.Arguments) startInfo.ArgumentList.Add(argument);
        if (!command.Visible)
        {
            startInfo.RedirectStandardOutput = true;
            startInfo.RedirectStandardError = true;
            startInfo.CreateNoWindow = true;
        }

        using var process = new Process { StartInfo = startInfo };
        var timer = Stopwatch.StartNew();
        try
        {
            process.Start();
            Task<string> stdout = command.Visible ? Task.FromResult(string.Empty) : ReadBoundedAsync(process.StandardOutput, cancellationToken);
            Task<string> stderr = command.Visible ? Task.FromResult(string.Empty) : ReadBoundedAsync(process.StandardError, cancellationToken);
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            return new(command, process.ExitCode, OutputSanitizer.Sanitize(await stdout.ConfigureAwait(false)), OutputSanitizer.Sanitize(await stderr.ConfigureAwait(false)), timer.Elapsed, false);
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited) process.Kill(true);
            return new(command, null, string.Empty, "Operation cancelled.", timer.Elapsed, false, true);
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return new(command, null, string.Empty, OutputSanitizer.Sanitize(exception.Message), timer.Elapsed, false);
        }
    }

    private static async Task<string> ReadBoundedAsync(StreamReader reader, CancellationToken cancellationToken)
    {
        var buffer = new char[4096];
        var output = new StringBuilder();
        while (output.Length < MaximumOutputCharacters)
        {
            int count = await reader.ReadAsync(buffer.AsMemory(0, Math.Min(buffer.Length, MaximumOutputCharacters - output.Length)), cancellationToken).ConfigureAwait(false);
            if (count == 0) break;
            output.Append(buffer, 0, count);
        }
        if (output.Length == MaximumOutputCharacters) output.AppendLine("[OUTPUT MAY BE TRUNCATED]");
        return output.ToString();
    }

    private static string? ResolveExecutable(string executable)
    {
        if (Path.IsPathFullyQualified(executable)) return File.Exists(executable) ? executable : null;

        string fileName = Path.GetFileName(executable);
        string windowsFileName = OperatingSystem.IsWindows() && Path.GetExtension(fileName).Length == 0 ? fileName + ".exe" : fileName;
        string? path = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrWhiteSpace(path))
        {
            foreach (string directory in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                string candidate = Path.Combine(directory.Trim('"'), windowsFileName);
                if (File.Exists(candidate)) return candidate;
            }
        }

        if (!OperatingSystem.IsWindows()) return null;
        foreach (string candidate in GetKnownWindowsCandidates(windowsFileName))
        {
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }

    private static IEnumerable<string> GetKnownWindowsCandidates(string fileName)
    {
        string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string localApplications = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs");
        if (fileName.Equals("aws.exe", StringComparison.OrdinalIgnoreCase)) yield return Path.Combine(programFiles, "Amazon", "AWSCLIV2", fileName);
        if (fileName.Equals("git.exe", StringComparison.OrdinalIgnoreCase)) yield return Path.Combine(programFiles, "Git", "cmd", fileName);
        if (fileName.Equals("pwsh.exe", StringComparison.OrdinalIgnoreCase))
        {
            yield return Path.Combine(programFiles, "PowerShell", "7", fileName);
            yield return Path.Combine(localApplications, "PowerShell", "7", fileName);
        }
        if (fileName.Equals("winget.exe", StringComparison.OrdinalIgnoreCase)) yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WindowsApps", fileName);
    }
}
