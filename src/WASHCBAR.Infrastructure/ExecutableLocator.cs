using WASHCBAR.Application;

namespace WASHCBAR.Infrastructure;

public sealed class ExecutableLocator : IExecutableLocator
{
    public string? Resolve(string executable)
    {
        string fileName = Path.GetFileName(executable);
        string windowsFileName = OperatingSystem.IsWindows() && Path.GetExtension(fileName).Length == 0 ? fileName + ".exe" : fileName;
        string? path = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrWhiteSpace(path))
        {
            foreach (string directory in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                string candidate = Path.Combine(directory.Trim('"'), windowsFileName);
                if (File.Exists(candidate)) return Path.GetFullPath(candidate);
            }
        }
        if (!OperatingSystem.IsWindows()) return null;
        string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string localPrograms = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs");
        string[] candidates = windowsFileName.ToLowerInvariant() switch
        {
            "aws.exe" => [Path.Combine(programFiles, "Amazon", "AWSCLIV2", windowsFileName)],
            "git.exe" => [Path.Combine(programFiles, "Git", "cmd", windowsFileName)],
            "pwsh.exe" => [Path.Combine(programFiles, "PowerShell", "7", windowsFileName), Path.Combine(localPrograms, "PowerShell", "7", windowsFileName)],
            "winget.exe" => [Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WindowsApps", windowsFileName)],
            _ => [],
        };
        return candidates.FirstOrDefault(File.Exists);
    }
}
