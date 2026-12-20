using System;
using System.Globalization;
using System.Resources;
using System.Threading;
using System.Threading.Tasks;
using DraftEngine.App.Configuration;
using DraftEngine.App.Services.Licensing;
using DraftEngine.App.Services.Localization;
using DraftEngine.App.Services.Settings;
using DraftEngine.App.ViewModels;
using DraftEngine.Core.Interfaces;
using DraftEngine.Core.Licensing;

namespace DraftEngine.App.Tests;

/// <summary>
/// The Settings and About license sections open the modal activation window and refresh the
/// plan UI after a successful activation, without an app restart.
/// </summary>
public sealed class LicenseActivationWiringTests
{
    private static readonly LicenseEvaluation ProEvaluation =
        new(LicenseStatus.Valid, new LicensePayload { Tier = "Pro" }, "Valid license.");

    [Fact]
    public async Task Settings_OpenActivationWindow_RefreshesPlanAfterActivation()
    {
        var localization = CreateLocalization();
        var license = new FakeLicenseService();
        var plan = new PlanService(license);
        var dialog = new FakeActivationDialog { Result = true };
        var viewModel = new SettingsViewModel(
            new FakeSettingsService(),
            localization: localization,
            licenseService: license,
            planService: plan,
            licenseActivationDialog: dialog);

        Assert.Equal(localization.GetString("Plan.State.Free"), viewModel.CurrentPlanText);

        await viewModel.OpenActivationWindowCommand.ExecuteAsync(null);

        Assert.Equal(1, dialog.ShowCount);
        Assert.Equal(1, license.LoadCount);
        Assert.Equal(PlanState.Pro, plan.State);
        Assert.Equal(localization.GetString("Plan.State.Pro"), viewModel.CurrentPlanText);
        Assert.Equal(
            LicenseStatusFormatter.Format(localization, ProEvaluation),
            viewModel.LicenseStatusText);
    }

    [Fact]
    public async Task Settings_OpenActivationWindow_Cancelled_DoesNotRefreshPlan()
    {
        var localization = CreateLocalization();
        var license = new FakeLicenseService();
        var plan = new PlanService(license);
        var dialog = new FakeActivationDialog { Result = false };
        var viewModel = new SettingsViewModel(
            new FakeSettingsService(),
            localization: localization,
            licenseService: license,
            planService: plan,
            licenseActivationDialog: dialog);

        await viewModel.OpenActivationWindowCommand.ExecuteAsync(null);

        Assert.Equal(1, dialog.ShowCount);
        Assert.Equal(0, license.LoadCount);
        Assert.Equal(PlanState.Free, plan.State);
        Assert.Equal(localization.GetString("Plan.State.Free"), viewModel.CurrentPlanText);
    }

    [Fact]
    public async Task About_OpenActivationWindow_RefreshesPlanAfterActivation()
    {
        var localization = CreateLocalization();
        var license = new FakeLicenseService();
        var plan = new PlanService(license);
        var dialog = new FakeActivationDialog { Result = true };
        var options = new AppOptions();
        options.Features.LicensingEnabled = true;
        var viewModel = new AboutViewModel(
            options,
            license,
            planService: plan,
            localization: localization,
            licenseActivationDialog: dialog);

        Assert.False(viewModel.IsLicensed);
        Assert.Equal(localization.GetString("Plan.State.Free"), viewModel.CurrentPlanText);

        await viewModel.OpenActivationWindowCommand.ExecuteAsync(null);

        Assert.Equal(1, dialog.ShowCount);
        Assert.Equal(1, license.LoadCount);
        Assert.True(viewModel.IsLicensed);
        Assert.Equal(PlanState.Pro, plan.State);
        Assert.Equal(localization.GetString("Plan.State.Pro"), viewModel.CurrentPlanText);
        Assert.Equal(
            LicenseStatusFormatter.Format(localization, ProEvaluation),
            viewModel.LicenseStatus);
    }

    [Fact]
    public async Task About_OpenActivationWindow_Cancelled_DoesNothing()
    {
        var localization = CreateLocalization();
        var license = new FakeLicenseService();
        var plan = new PlanService(license);
        var dialog = new FakeActivationDialog { Result = false };
        var options = new AppOptions();
        options.Features.LicensingEnabled = true;
        var viewModel = new AboutViewModel(
            options,
            license,
            planService: plan,
            localization: localization,
            licenseActivationDialog: dialog);

        await viewModel.OpenActivationWindowCommand.ExecuteAsync(null);

        Assert.Equal(1, dialog.ShowCount);
        Assert.Equal(0, license.LoadCount);
        Assert.False(viewModel.IsLicensed);
        Assert.Equal(localization.GetString("Plan.State.Free"), viewModel.CurrentPlanText);
    }

    [Fact]
    public void ChangeKeyStrings_ExistInAllFourLanguages()
    {
        var resources = new ResourceManager(
            "DraftEngine.App.Resources.Strings", typeof(LocalizationService).Assembly);
        foreach (var key in new[] { "License.ChangeKey", "License.ChangeKeyAutomation" })
        {
            foreach (var language in new[] { "en", "fr", "ar", "es" })
            {
                var value = resources.GetString(key, CultureInfo.GetCultureInfo(language));
                Assert.False(string.IsNullOrWhiteSpace(value), $"{key} missing in {language}");
            }
        }
    }

    private static LocalizationService CreateLocalization()
    {
        var localization = new LocalizationService(
            new MemoryLanguageStore(), () => CultureInfo.GetCultureInfo("en-US"));
        localization.InitializeAsync().GetAwaiter().GetResult();
        LocalizationSource.Initialize(localization);
        return localization;
    }

    private sealed class MemoryLanguageStore : ILanguagePreferenceStore
    {
        private string? _value;
        public string? Load() => _value;
        public void Save(string languageCode) => _value = languageCode;
    }

    private sealed class FakeActivationDialog : ILicenseActivationDialogService
    {
        public bool Result { get; set; }
        public int ShowCount { get; private set; }

        public bool ShowDialog()
        {
            ShowCount++;
            return Result;
        }
    }

    private sealed class FakeLicenseService : DraftEngine.App.Services.Licensing.ILicenseService
    {
        public bool IsEnabled { get; set; } = true;

        public LicenseEvaluation Current { get; set; } =
            new(LicenseStatus.Missing, null, "No license has been activated.");

        public int LoadCount { get; private set; }

        public Task<LicenseEvaluation> LoadAsync(CancellationToken cancellationToken = default)
        {
            LoadCount++;
            Current = ProEvaluation;
            return Task.FromResult(Current);
        }

        public Task<LicenseEvaluation> ActivateAsync(
            string licenseKey,
            CancellationToken cancellationToken = default)
        {
            Current = ProEvaluation;
            return Task.FromResult(Current);
        }
    }

    private sealed class FakeSettingsService : IAppSettingsService
    {
        public AppSettings Current { get; } = new();

        public event Action? SettingsChanged
        {
            add { }
            remove { }
        }

        public Task<AppSettings> ReloadAsync() => Task.FromResult(Current);

        public Task SaveAsync(AppSettings settings) => Task.CompletedTask;

        public Task<IContractAiService?> CreateAiServiceAsync() =>
            Task.FromResult<IContractAiService?>(null);

        public IContractAiService? CreateAiService(string apiKey, string model) => null;
    }
}
