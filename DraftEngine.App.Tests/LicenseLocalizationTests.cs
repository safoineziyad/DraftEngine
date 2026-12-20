using System.Globalization;
using DraftEngine.App.Services.Licensing;
using DraftEngine.App.Services.Localization;
using DraftEngine.Core.Licensing;

namespace DraftEngine.App.Tests;

/// <summary>
/// The license UI must show localized status text for every verification result in all four
/// languages. Core keeps English fallback messages for callers without a localization service.
/// </summary>
public sealed class LicenseLocalizationTests
{
    private static readonly LicenseStatus[] Statuses =
    [
        LicenseStatus.Disabled,
        LicenseStatus.Missing,
        LicenseStatus.Malformed,
        LicenseStatus.InvalidSignature,
        LicenseStatus.InvalidPayload,
        LicenseStatus.NotYetValid,
        LicenseStatus.Expired,
        LicenseStatus.InGrace,
        LicenseStatus.Revoked,
        LicenseStatus.MachineMismatch,
        LicenseStatus.ClockRollback,
        LicenseStatus.Valid,
    ];

    [Fact]
    public async Task Formatter_ReturnsLocalizedTextForEveryStatusInAllLanguages()
    {
        var store = new MemoryLanguageStore();
        var localization = new LocalizationService(
            store,
            () => CultureInfo.GetCultureInfo("en-US"));
        await localization.InitializeAsync();

        foreach (var language in new[] { "en", "fr", "ar", "es" })
        {
            await localization.SetLanguageAsync(language);
            foreach (var status in Statuses)
            {
                var evaluation = new LicenseEvaluation(
                    status,
                    new LicensePayload { Tier = "Pro" },
                    "English fallback");
                var text = LicenseStatusFormatter.Format(localization, evaluation);
                Assert.False(string.IsNullOrWhiteSpace(text), $"{status} missing in {language}");
                Assert.DoesNotContain("English fallback", text, StringComparison.Ordinal);
            }

            var validUntil = LicenseStatusFormatter.Format(
                localization,
                new LicenseEvaluation(
                    LicenseStatus.Valid,
                    new LicensePayload
                    {
                        Tier = "Pro",
                        ExpiresAt = DateTimeOffset.Parse(
                            "2030-01-02T00:00:00Z", CultureInfo.InvariantCulture),
                    },
                    "English fallback"));
            Assert.False(string.IsNullOrWhiteSpace(validUntil));
            Assert.DoesNotContain("English fallback", validUntil, StringComparison.Ordinal);
        }
    }

    private sealed class MemoryLanguageStore : ILanguagePreferenceStore
    {
        private string? _value;
        public string? Load() => _value;
        public void Save(string language) => _value = language;
    }
}
