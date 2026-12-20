using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DraftEngine.App.Configuration;
using DraftEngine.App.Services;
using DraftEngine.App.Services.Localization;
using DraftEngine.App.Services.Licensing;
using DraftEngine.App.Services.Updates;
using Serilog;
using DraftEngine.Core.Interfaces;
using DraftEngine.Core.Licensing;

namespace DraftEngine.App.ViewModels;

/// <summary>
/// About &amp; Help page: version, log folder, privacy summary, notify-only update check and
/// license status. It performs no network call unless the update check feature is enabled and
/// the user presses the button.
/// </summary>
public partial class AboutViewModel : ObservableObject, INavigationAware
{
    private readonly AppOptions _options;
    private readonly UpdateFlowViewModel? _updates;
    private readonly DraftEngine.App.Services.Licensing.ILicenseService _licenseService;
    private readonly IPlanService? _planService;
    private readonly ILocalizationService _localization;
    private readonly ILicenseActivationDialogService? _activationDialog;

    /// <summary>Localized string with an English fallback when the resource service is not ready.</summary>
    private static string L(string key, string fallback, params object[] arguments)
    {
        var value = DraftEngine.App.Services.Localization.LocalizationSource.Current.Service?.GetString(key, arguments);
        if (string.IsNullOrEmpty(value) || value == key || value == $"[{key}]")
        {
            return arguments.Length == 0
                ? fallback
                : string.Format(System.Globalization.CultureInfo.CurrentCulture, fallback, arguments);
        }

        return value;
    }

    /// <summary>Page title shown in the header.</summary>
    public string PageTitle =>
        DraftEngine.App.Services.Localization.LocalizationSource.Current.Service?.GetString("About.PageTitle")
        ?? "About & Help";

    /// <summary>The running version (single source of truth: the csproj Version).</summary>
    public string VersionText => AppVersion.Display;

    /// <summary>The commit and UTC build date embedded in the running assembly.</summary>
    public string BuildStampText => AppVersion.BuildStamp;

    /// <summary>The folder that holds rolling log files.</summary>
    public string LogFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "DraftEngine",
        "logs");

    /// <summary>The local data folder holding the database and settings.</summary>
    public string DataFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "DraftEngine");

    /// <summary>Version, OS and runtime only: no contract data, paths or identifiers.</summary>
    public string DiagnosticsText =>
        $"DraftEngine {AppVersion.Display}{Environment.NewLine}" +
        $"Windows {Environment.OSVersion.VersionString}{Environment.NewLine}" +
        $".NET {RuntimeInformation.FrameworkDescription}";

    /// <summary>Copies the content-free diagnostics summary to the clipboard.</summary>
    [RelayCommand]
    private void CopyDiagnostics()
    {
        try
        {
            Clipboard.SetText(DiagnosticsText);
            UpdateStatus = L("About.Status.DiagnosticsCopied", "Diagnostics copied (version, Windows and .NET only).");
        }
        catch (Exception)
        {
            UpdateStatus = L("Common.ClipboardUnavailable", "The clipboard is unavailable.");
        }
    }

    /// <summary>Signed update flow shared with the banner and Settings (null in unit tests).</summary>
    public UpdateFlowViewModel? Updates => _updates;

    /// <summary>True when offline licensing is enabled in configuration.</summary>
    public bool IsLicensingEnabled => _options.Features.LicensingEnabled;
    public string CurrentPlanText =>
        _localization.GetString($"Plan.State.{_planService?.State ?? PlanState.Free}");

    /// <summary>Status line for the last update check.</summary>
    [ObservableProperty]
    private string updateStatus = string.Empty;

    /// <summary>The license key being entered (never logged).</summary>
    [ObservableProperty]
    private string licenseKey = string.Empty;

    /// <summary>Friendly license status text.</summary>
    [ObservableProperty]
    private string licenseStatus = L("About.Status.NoLicense", "No license has been activated.");

    /// <summary>True when a usable license is active.</summary>
    [ObservableProperty]
    private bool isLicensed;

    /// <summary>Creates the page.</summary>
    public AboutViewModel(
        AppOptions options,
        DraftEngine.App.Services.Licensing.ILicenseService licenseService,
        UpdateFlowViewModel? updates = null,
        IPlanService? planService = null,
        ILocalizationService? localization = null,
        ILicenseActivationDialogService? licenseActivationDialog = null)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _licenseService = licenseService ?? throw new ArgumentNullException(nameof(licenseService));
        _updates = updates;
        _planService = planService;
        _localization = localization ?? LocalizationSource.Current.Service ?? new LocalizationService();
        _activationDialog = licenseActivationDialog;
        LicenseStatus = LicenseStatusFormatter.Format(_localization, _licenseService.Current);
        _localization.LanguageChanged += OnLanguageChanged;
    }

    /// <inheritdoc />
    public void OnNavigatedTo(object? parameter)
    {
        _ = LoadLicenseAsync();
    }

    /// <summary>Opens the log folder in Explorer; failures are logged, never surfaced as errors.</summary>
    [RelayCommand]
    private void OpenLogFolder()
    {
        try
        {
            Directory.CreateDirectory(LogFolder);
            Process.Start(new ProcessStartInfo(LogFolder) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Could not open the log folder.");
            UpdateStatus = L("About.Status.LogsOpenFailed", "The log folder could not be opened.");
        }
    }

    /// <summary>Opens the local data folder in Explorer.</summary>
    [RelayCommand]
    private void OpenDataFolder()
    {
        try
        {
            Directory.CreateDirectory(DataFolder);
            Process.Start(new ProcessStartInfo(DataFolder) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Could not open the data folder.");
            UpdateStatus = L("About.Status.DataOpenFailed", "The data folder could not be opened.");
        }
    }

    /// <summary>Verifies and stores a signed license key locally.</summary>
    [RelayCommand]
    private async Task ActivateLicenseAsync()
    {
        if (!IsLicensingEnabled)
        {
            LicenseStatus = _localization.GetString("License.Status.Disabled");
            return;
        }

        try
        {
            var evaluation = await _licenseService.ActivateAsync(LicenseKey);
            ApplyLicense(evaluation);
            if (evaluation.IsUsable)
            {
                LicenseKey = string.Empty;
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "License activation failed.");
            LicenseStatus = _localization.GetString("License.Status.ActivationFailed");
        }
    }

    /// <summary>Opens the modal activation window and refreshes the plan UI after a successful activation.</summary>
    [RelayCommand]
    private async Task OpenActivationWindowAsync()
    {
        if (!IsLicensingEnabled)
        {
            IsLicensed = false;
            LicenseStatus = _localization.GetString("License.Status.Disabled");
            OnPropertyChanged(nameof(CurrentPlanText));
            return;
        }

        if (_activationDialog is null || !_activationDialog.ShowDialog())
        {
            return;
        }

        try
        {
            ApplyLicense(await _licenseService.LoadAsync());
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Could not reload the license after activation.");
            LicenseStatus = _localization.GetString("License.Status.LoadFailed");
        }
    }

    private async Task LoadLicenseAsync()
    {
        if (!IsLicensingEnabled)
        {
            IsLicensed = false;
            LicenseStatus = _localization.GetString("License.Status.Disabled");
            OnPropertyChanged(nameof(CurrentPlanText));
            return;
        }

        try
        {
            ApplyLicense(await _licenseService.LoadAsync());
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Could not read the saved license.");
            LicenseStatus = _localization.GetString("License.Status.LoadFailed");
        }
    }

    private void ApplyLicense(DraftEngine.Core.Licensing.LicenseEvaluation evaluation)
    {
        IsLicensed = evaluation.IsUsable;
        LicenseStatus = LicenseStatusFormatter.Format(_localization, evaluation);
        OnPropertyChanged(nameof(CurrentPlanText));
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        LicenseStatus = LicenseStatusFormatter.Format(_localization, _licenseService.Current);
        OnPropertyChanged(nameof(CurrentPlanText));
        OnPropertyChanged(nameof(PageTitle));
    }
}
