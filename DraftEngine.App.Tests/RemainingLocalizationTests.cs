using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Resources;
using System.Text;
using System.Threading.Tasks;
using DraftEngine.App.Services.Localization;
using DraftEngine.App.Services.Settings;
using DraftEngine.App.ViewModels;
using DraftEngine.Core.Interfaces;
using DraftEngine.Core.Models;

namespace DraftEngine.App.Tests;

/// <summary>
/// Remaining user-facing labels: contract type names in rows, contract lists and the clause
/// manager, default AI provider profile names, and the unexpected-error dialog.
/// </summary>
public sealed class RemainingLocalizationTests : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(), "de-loc-remaining-" + Guid.NewGuid().ToString("N"));

    public RemainingLocalizationTests() => Directory.CreateDirectory(_directory);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
            // Best-effort temp cleanup.
        }
    }

    [Fact]
    public async Task ContractRow_ContractType_IsLocalized()
    {
        var localization = await CreateLocalizationAsync("fr");
        var row = new ContractRowViewModel(new Contract { ContractType = "Mutual NDA" }, localization);

        Assert.Equal("Accord de confidentialité réciproque", row.ContractType);

        await localization.SetLanguageAsync("ar");
        Assert.Equal(localization.GetString("Wizard.Type.MutualNda.Name"), row.ContractType);
        Assert.NotEqual("Mutual NDA", row.ContractType);
    }

    [Fact]
    public async Task ClauseManager_ContractTypes_AreLocalized_WithCanonicalIds()
    {
        var localization = await CreateLocalizationAsync("fr");
        var viewModel = new ClauseManagerViewModel(new FakeClauseService(), localization);

        Assert.NotEmpty(viewModel.ContractTypes);
        Assert.All(viewModel.ContractTypes, option => Assert.Contains(" ", option.DisplayName));
        Assert.Equal(
            "Accord de confidentialité réciproque",
            viewModel.ContractTypes.First(option => option.Id == "Mutual NDA").DisplayName);
        // The selected filter keeps the canonical contract type id used for queries.
        Assert.Equal("Mutual NDA", viewModel.SelectedContractType);

        await localization.SetLanguageAsync("en");
        Assert.Equal(
            "Mutual NDA",
            viewModel.ContractTypes.First(option => option.Id == "Mutual NDA").DisplayName);
    }

    [Fact]
    public async Task DefaultProfileNames_AreLocalized()
    {
        await CreateLocalizationAsync("fr");
        var protector = new EncodingProtector();

        var legacyPath = Path.Combine(_directory, "legacy.json");
        var legacyKey = "enc:" + Convert.ToBase64String(Encoding.UTF8.GetBytes("sk-legacy"));
        File.WriteAllText(
            legacyPath,
            "{\"OpenAiApiKeyProtected\":\"" + legacyKey + "\",\"OpenAiModel\":\"legacy-model\"," +
            "\"OpenAiBaseUrl\":\"http://localhost:11434/v1/\",\"UseCustomOpenAiEndpoint\":true}",
            Encoding.UTF8);
        var legacy = new AppSettingsService(protector, new NullHttpClientFactory(), legacyPath);
        Assert.Equal("Fournisseur par défaut", Assert.Single(legacy.Current.AiProfiles).Name);

        var namedPath = Path.Combine(_directory, "named.json");
        File.WriteAllText(
            namedPath,
            "{\"AiProfiles\":[{\"Id\":\"p1\",\"Name\":\"\",\"Preset\":0,\"BaseUrl\":\"\",\"Model\":\"m\",\"ApiKeyProtected\":\"\"}],\"ActiveAiProfileId\":\"p1\"}",
            Encoding.UTF8);
        var named = new AppSettingsService(protector, new NullHttpClientFactory(), namedPath);
        Assert.Equal("Fournisseur IA", named.Current.AiProfiles[0].Name);
    }

    [Fact]
    public void NewKeys_ExistInAllFourLanguages_AndFormatTheError()
    {
        var resources = new ResourceManager(
            "DraftEngine.App.Resources.Strings", typeof(LocalizationService).Assembly);
        foreach (var key in new[]
                 {
                     "Common.UnexpectedError",
                     "Settings.DefaultProviderName",
                     "Settings.AiProviderName",
                 })
        {
            foreach (var language in new[] { "en", "fr", "ar", "es" })
            {
                var value = resources.GetString(key, CultureInfo.GetCultureInfo(language));
                Assert.False(string.IsNullOrWhiteSpace(value), $"{key} missing in {language}");
                if (key == "Common.UnexpectedError")
                {
                    Assert.Contains("BOOM", string.Format(CultureInfo.InvariantCulture, value, "BOOM"));
                }
            }
        }
    }

    private static async Task<LocalizationService> CreateLocalizationAsync(string language)
    {
        var localization = new LocalizationService(
            new MemoryLanguageStore(), () => CultureInfo.GetCultureInfo("en-US"));
        await localization.InitializeAsync();
        await localization.SetLanguageAsync(language);
        LocalizationSource.Initialize(localization);
        return localization;
    }

    private sealed class MemoryLanguageStore : ILanguagePreferenceStore
    {
        private string? _value;
        public string? Load() => _value;
        public void Save(string languageCode) => _value = languageCode;
    }

    private sealed class FakeClauseService : IClauseManagementService
    {
        public Task<List<Clause>> GetClausesAsync(
            string contractType, string? category = null, string? source = null) =>
            Task.FromResult(new List<Clause>());

        public Task<List<Clause>> GetUserClausesAsync(string contractType) =>
            Task.FromResult(new List<Clause>());

        public Task<Clause> CreateUserClauseAsync(string contractType, Clause clause) =>
            Task.FromResult(clause);

        public Task<Clause?> UpdateUserClauseAsync(int clauseId, Clause clause) =>
            Task.FromResult<Clause?>(clause);

        public Task DuplicateClauseAsync(int sourceClauseId, string contractType) =>
            Task.CompletedTask;

        public Task ArchiveUserClauseAsync(int clauseId) => Task.CompletedTask;

        public Task<(bool IsValid, IEnumerable<string> UnknownKeys)> ValidatePlaceholdersAsync(
            string bodyTemplate) =>
            Task.FromResult<(bool, IEnumerable<string>)>((true, Array.Empty<string>()));
    }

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
