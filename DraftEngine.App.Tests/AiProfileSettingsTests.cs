using System.IO;
using System.Net.Http;
using System.Text;
using DraftEngine.App.Services.Localization;
using DraftEngine.App.Services.Settings;
using DraftEngine.App.ViewModels;
using DraftEngine.Core.Enums;
using DraftEngine.Core.Models;

namespace DraftEngine.App.Tests;

/// <summary>
/// AI provider profiles round-trip through settings.json with per-profile encrypted keys, and a
/// legacy single-key file is migrated into one profile without losing the key.
/// </summary>
public sealed class AiProfileSettingsTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "de-ai-profiles-" + Guid.NewGuid().ToString("N"));
    private readonly string _path;

    public AiProfileSettingsTests()
    {
        Directory.CreateDirectory(_directory);
        _path = Path.Combine(_directory, "settings.json");
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
            // Best-effort cleanup; the temp folder is disposable.
        }
    }

    [Fact]
    public async Task Profiles_RoundTrip_AndKeysAreEncryptedOnDisk()
    {
        var service = CreateService();
        await service.SaveAsync(new AppSettings
        {
            AiProfiles =
            {
                new AiProfile
                {
                    Id = "local",
                    Name = "Local Ollama",
                    Preset = AiProviderPreset.Ollama,
                    BaseUrl = "http://localhost:11434/v1/",
                    Model = "llama3.1:8b",
                    ApiKey = string.Empty,
                },
                new AiProfile
                {
                    Id = "remote",
                    Name = "Remote",
                    Preset = AiProviderPreset.OpenAiCompatible,
                    BaseUrl = "https://api.example.test/v1/",
                    Model = "self-hosted-model",
                    ApiKey = "sk-super-secret-value",
                },
            },
            ActiveAiProfileId = "remote",
        });

        var onDisk = await File.ReadAllTextAsync(_path);
        Assert.DoesNotContain("sk-super-secret-value", onDisk);

        var reloaded = CreateService();
        Assert.Equal(2, reloaded.Current.AiProfiles.Count);
        Assert.Equal("remote", reloaded.Current.ActiveAiProfileId);
        Assert.Equal("sk-super-secret-value", reloaded.Current.ActiveAiProfile!.ApiKey);
        Assert.Equal("self-hosted-model", reloaded.Current.ActiveAiProfile.Model);
        // The legacy single-provider fields mirror the active profile.
        Assert.Equal("self-hosted-model", reloaded.Current.OpenAiModel);
        Assert.Equal("sk-super-secret-value", reloaded.Current.OpenAiApiKey);
    }

    [Fact]
    public void LegacySingleKeyFile_BecomesOneProfile()
    {
        var json = """
        {
          "OpenAiApiKeyProtected": "enc:c2stbGVnYWN5LWtleQ==",
          "OpenAiModel": "legacy-model",
          "OpenAiBaseUrl": "http://localhost:11434/v1/",
          "UseCustomOpenAiEndpoint": true
        }
        """;
        File.WriteAllText(_path, json, Encoding.UTF8);

        var service = CreateService();

        var profile = Assert.Single(service.Current.AiProfiles);
        Assert.Equal("sk-legacy-key", profile.ApiKey);
        Assert.Equal("legacy-model", profile.Model);
        Assert.Equal(AiProviderPreset.Custom, profile.Preset);
        Assert.Equal("http://localhost:11434/v1/", profile.BaseUrl);
    }

    [Fact]
    public async Task SavingWithoutProfiles_DoesNotWipeConfiguredProfiles()
    {
        var service = CreateService();
        await service.SaveAsync(new AppSettings
        {
            AiProfiles = { new AiProfile { Id = "p1", Name = "P1", Model = "m1", ApiKey = "sk-key-1" } },
            ActiveAiProfileId = "p1",
        });

        // Theme/language stores build a fresh settings object; that must preserve providers.
        await service.SaveAsync(new AppSettings { Theme = "Dark" });

        Assert.Single(service.Current.AiProfiles);
        Assert.Equal("m1", service.Current.ActiveAiProfile!.Model);
        Assert.Equal("Dark", service.Current.Theme);
    }

    [Theory]
    [InlineData("MA", false, AiDataMode.Disabled)]
    [InlineData("US", true, AiDataMode.Disabled)]
    [InlineData("FR", false, AiDataMode.CloudWithConsent)]
    public void DefaultMode_UsesMoroccoRegionOrExplicitPreference(
        string regionCode,
        bool useMoroccoDefaults,
        AiDataMode expected)
    {
        Assert.Equal(expected, AiDataModeDefaults.GetDefault(regionCode, useMoroccoDefaults));
    }

    [Fact]
    public async Task AiDataModeAndConsentMetadata_RoundTrip()
    {
        var consentAt = new DateTimeOffset(2026, 11, 15, 19, 0, 0, TimeSpan.Zero);
        var service = CreateService();

        await service.SaveAsync(new AppSettings
        {
            AiDataMode = AiDataMode.LocalOnly,
            UseMoroccoDataProtectionDefaults = true,
            AiDataConsentAccepted = true,
            AiDataConsentAcceptedAtUtc = consentAt,
            AiDataConsentMode = AiDataMode.CloudWithConsent,
        });

        var reloaded = CreateService();
        Assert.Equal(AiDataMode.LocalOnly, reloaded.Current.AiDataMode);
        Assert.True(reloaded.Current.UseMoroccoDataProtectionDefaults);
        Assert.True(reloaded.Current.HasCloudAiConsent);
        Assert.Equal(consentAt, reloaded.Current.AiDataConsentAcceptedAtUtc);
        Assert.Equal(AiDataMode.CloudWithConsent, reloaded.Current.AiDataConsentMode);
    }

    [Fact]
    public void LegacyConsentWithoutTimestamp_IsNotTreatedAsCurrentCloudConsent()
    {
        File.WriteAllText(_path, """{"AiDataConsentAccepted":true}""", Encoding.UTF8);

        var service = CreateService();

        Assert.False(service.Current.AiDataConsentAccepted);
        Assert.False(service.Current.HasCloudAiConsent);
    }

    [Fact]
    public async Task SavingCustomProviderProfile_PreservesNameAndBaseUrl()
    {
        var service = CreateService();
        var customProfile = new AiProfile
        {
            Id = "custom-gw",
            Name = "Corporate Gateway",
            Preset = AiProviderPreset.Custom,
            BaseUrl = "https://gateway.internal.example/v1/",
            Model = "gpt-4o",
            ApiKey = "sk-custom-123456",
        };

        await service.SaveAsync(new AppSettings
        {
            AiProfiles = { customProfile },
            ActiveAiProfileId = "custom-gw",
        });

        var reloaded = CreateService();
        var saved = Assert.Single(reloaded.Current.AiProfiles);
        Assert.Equal("Corporate Gateway", saved.Name);
        Assert.Equal("https://gateway.internal.example/v1/", saved.BaseUrl);
        Assert.Equal(AiProviderPreset.Custom, saved.Preset);
        Assert.Equal("sk-custom-123456", saved.ApiKey);
    }

    [Fact]
    public async Task SettingsViewModel_PopulatesDefaultPresets_AndUpdatesModelsAndApiKeyState()
    {
        var service = CreateService();
        var localization = new LocalizationService();
        var vm = new SettingsViewModel(service, localization: localization);

        Assert.Contains(vm.PresetOptions, p => p.Preset == AiProviderPreset.OpenAiCompatible);
        Assert.Contains(vm.PresetOptions, p => p.Preset == AiProviderPreset.Anthropic);
        Assert.Contains(vm.PresetOptions, p => p.Preset == AiProviderPreset.Ollama);

        vm.SelectedPresetOption = vm.PresetOptions.First(p => p.Preset == AiProviderPreset.Anthropic);
        Assert.Equal("https://api.anthropic.com/v1/", vm.OpenAiBaseUrl);
        Assert.True(vm.IsApiKeyEnabled);
        Assert.Contains("claude-3-5-sonnet-20241022", vm.ModelOptions);
        Assert.Contains("claude-3-haiku-20240307", vm.ModelOptions);

        vm.SelectedPresetOption = vm.PresetOptions.First(p => p.Preset == AiProviderPreset.Ollama);
        Assert.Equal("http://localhost:11434/v1/", vm.OpenAiBaseUrl);
        Assert.False(vm.IsApiKeyEnabled);

        vm.SelectedPresetOption = vm.PresetOptions.First(p => p.Preset == AiProviderPreset.OpenAiCompatible);
        vm.OpenAiApiKey = string.Empty;
        await vm.FetchModelsCommand.ExecuteAsync(null);
        Assert.Contains("gpt-4o", vm.ModelOptions);
        Assert.Contains("gpt-4o-mini", vm.ModelOptions);
    }

    private AppSettingsService CreateService() => new(new EncodingProtector(), new NullHttpClientFactory(), _path);

    /// <summary>Reversible stand-in for DPAPI: DPAPI itself is unavailable in some test hosts.</summary>
    private sealed class EncodingProtector : ISecretProtector
    {
        public string Protect(string plaintext) =>
            "enc:" + Convert.ToBase64String(Encoding.UTF8.GetBytes(plaintext));

        public string? Unprotect(string protectedValue)
        {
            if (string.IsNullOrEmpty(protectedValue)) return null;
            if (!protectedValue.StartsWith("enc:", StringComparison.Ordinal)) return null;
            try
            {
                return Encoding.UTF8.GetString(Convert.FromBase64String(protectedValue[4..]));
            }
            catch (FormatException)
            {
                return null;
            }
        }
    }

    private sealed class NullHttpClientFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new();
    }
}
