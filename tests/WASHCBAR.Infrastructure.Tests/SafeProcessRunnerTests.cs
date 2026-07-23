using WASHCBAR.Domain;

namespace WASHCBAR.Infrastructure.Tests;

public sealed class SafeProcessRunnerTests
{
    [Fact]
    public void ApplicationConfigurationLoadsDefaultSsoStartUrl()
    {
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, """{"Application":{"DefaultSsoStartUrl":"https://example.awsapps.com/start/","SsoSetupGuidance":"Select the approved role."}}""");

            Application.ApplicationOptions options = ApplicationConfiguration.Load(path);

            Assert.Equal("https://example.awsapps.com/start/", options.DefaultSsoStartUrl);
            Assert.Equal("Select the approved role.", options.SsoSetupGuidance);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ApplicationConfigurationRejectsNonHttpsDefaultSsoStartUrl()
    {
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, """{"Application":{"DefaultSsoStartUrl":"http://example.test/start/"}}""");

            Assert.Throws<InvalidOperationException>(() => ApplicationConfiguration.Load(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ApplicationConfigurationUsesSafeDefaultsWhenTheRuntimeFileIsMissing()
    {
        string path = Path.Combine(Path.GetTempPath(), $"washcbar-missing-{Guid.NewGuid():N}.json");

        Application.ApplicationOptions options = ApplicationConfiguration.Load(path);

        Assert.Null(options.DefaultSsoStartUrl);
        Assert.Null(options.SsoSetupGuidance);
    }

    [Fact]
    public async Task UserSettingsStorePersistsProvidedAndEmptyValues()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"washcbar-settings-{Guid.NewGuid():N}");
        string path = Path.Combine(directory, "user-settings.json");
        try
        {
            var store = new UserSettingsStore(path);
            await store.SaveAsync(new("https://git-codecommit.us-east-1.amazonaws.com/v1/repos/example", "https://example.awsapps.com/start/"), CancellationToken.None);
            await store.SaveAsync(new(string.Empty, string.Empty), CancellationToken.None);

            Application.UserSettings settings = await store.LoadAsync(CancellationToken.None);

            Assert.Equal(string.Empty, settings.LastRepositoryUrl);
            Assert.Equal(string.Empty, settings.LastSsoStartUrl);
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    [Fact]
    public async Task UserSettingsStoreClearRemovesSavedValues()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"washcbar-settings-{Guid.NewGuid():N}");
        string path = Path.Combine(directory, "user-settings.json");
        try
        {
            var store = new UserSettingsStore(path);
            await store.SaveAsync(new("https://git-codecommit.us-east-1.amazonaws.com/v1/repos/example", "https://example.awsapps.com/start/"), CancellationToken.None);
            await store.ClearAsync(CancellationToken.None);

            Application.UserSettings settings = await store.LoadAsync(CancellationToken.None);

            Assert.Null(settings.LastRepositoryUrl);
            Assert.Null(settings.LastSsoStartUrl);
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    [Fact]
    public async Task DryRunDoesNotStartApprovedExecutable()
    {
        var command = new ProcessCommand("git", ["config", "--global", "dangerous-test-value"]);
        ProcessResult result = await new SafeProcessRunner().RunAsync(command, true, CancellationToken.None);
        Assert.True(result.WasDryRun); Assert.Null(result.ExitCode);
    }

    [Fact]
    public async Task RejectsUnapprovedExecutableEvenInDryRun()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => new SafeProcessRunner().RunAsync(new("arbitrary-tool", []), true, CancellationToken.None));
    }

    [Fact]
    public async Task MissingApprovedExecutableReturnsUsefulResult()
    {
        string missingPath = Path.Combine(Path.GetTempPath(), "washcbar-missing", "aws.exe");
        ProcessResult result = await new SafeProcessRunner().RunAsync(new(missingPath, ["--version"]), false, CancellationToken.None);
        Assert.Null(result.ExitCode);
        Assert.Contains("was not found", result.StandardError);
    }
}
