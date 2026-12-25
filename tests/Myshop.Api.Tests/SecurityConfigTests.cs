using System.Text.Json;
using Xunit;

namespace Myshop.Api.Tests;

public class SecurityConfigTests
{
    [Fact]
    public void AppSettings_ShouldNotContainHardcodedProductionSecrets()
    {
        var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        var appSettingsPath = Path.Combine(repoRoot, "src", "Myshop.Api", "appsettings.json");

        if (!File.Exists(appSettingsPath))
        {
            return;
        }

        var content = File.ReadAllText(appSettingsPath);
        Assert.DoesNotContain("pooler.supabase.com", content, StringComparison.OrdinalIgnoreCase);

        using var doc = JsonDocument.Parse(content);
        if (doc.RootElement.TryGetProperty("Jwt", out var jwt) && jwt.TryGetProperty("Key", out var key))
        {
            Assert.True(string.IsNullOrWhiteSpace(key.GetString()), "Jwt:Key must be empty in committed appsettings.json.");
        }
    }
}
