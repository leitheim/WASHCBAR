using System.Text.Json;
using WASHCBAR.Application;

namespace WASHCBAR.Infrastructure;

public static class ApplicationConfiguration
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    public static ApplicationOptions Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!File.Exists(path)) return new(null, null);

        string json = File.ReadAllText(path);
        ConfigurationDocument? document = JsonSerializer.Deserialize<ConfigurationDocument>(
            json,
            SerializerOptions);
        string? startUrl = document?.Application?.DefaultSsoStartUrl;
        if (!string.IsNullOrWhiteSpace(startUrl) &&
            (!Uri.TryCreate(startUrl, UriKind.Absolute, out Uri? uri) || uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new InvalidOperationException(
                "Application:DefaultSsoStartUrl must be a valid HTTPS URL in appsettings.json.");
        }

        return new(string.IsNullOrWhiteSpace(startUrl) ? null : startUrl, document?.Application?.SsoSetupGuidance);
    }

    private sealed record ConfigurationDocument(ApplicationSection? Application);
    private sealed record ApplicationSection(string? DefaultSsoStartUrl, string? SsoSetupGuidance);
}
