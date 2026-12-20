using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DraftEngine.Analysis;
using DraftEngine.App.Services;
using DraftEngine.App.Services.Analysis;
using DraftEngine.App.Services.Licensing;
using DraftEngine.App.Services.Settings;
using DraftEngine.Core.Interfaces;
using DraftEngine.Core.Licensing;
using DraftEngine.Documents.Builders;
using Serilog;

namespace DraftEngine.App.ViewModels;

/// <summary>Row wrapper for a finding in the Analyze page.</summary>
public sealed class FindingRowViewModel
{
    public FindingRowViewModel(AnalysisFinding finding, Func<string, string>? localize = null)
    {
        Finding = finding;
        var key = "Analyze.Severity." + finding.Severity;
        SeverityLabel = localize?.Invoke(key)
            ?? DraftEngine.App.Services.Localization.LocalizationSource.Current.Service?.GetString(key)
            ?? finding.Severity.ToString();
        IsAi = finding.IsAiGenerated;
    }

    public AnalysisFinding Finding { get; }
    public string SeverityLabel { get; }
    public string Title => Finding.Title;
    public string Category => Finding.Category;
    public string Explanation => Finding.Explanation;
    public string SuggestedFix => Finding.SuggestedFix;
    public string Quote => Finding.Quote;
    public bool IsAi { get; }
    public bool HasFix => !string.IsNullOrWhiteSpace(Finding.SuggestedFix);
}

/// <summary>Analyze page: import, deterministic review, optional consent-gated AI review and history.</summary>
public partial class AnalyzeViewModel : ObservableObject, INavigationAware
{
    private readonly IAnalysisService _analysisService;
    private readonly IAppSettingsService _settings;
    private readonly IPlanService? _planService;
    private readonly IUpgradeDialogService? _upgradeDialog;
    private AnalysisResult? _currentResult;
    private static readonly IReadOnlyList<ContractTypeOption> AllContractTypes =
    [
        new("MutualNda", "Mutual NDA"),
        new("OneWayNda", "One-Way NDA"),
        new("IndependentContractorAgreement", "Independent Contractor Agreement"),
        new("ConsultingAgreement", "Consulting Agreement"),
        new("Generic", "Other / generic contract")
    ];

    /// <summary>Page title shown in the header.</summary>
    public string PageTitle =>
        DraftEngine.App.Services.Localization.LocalizationSource.Current.Service?.GetString("Analyze.PageTitle")
        ?? "Analyze";

    /// <summary>Mandatory disclaimer shown with every result and export.</summary>
    public string Disclaimer => AnalysisResult.Disclaimer;

    public ObservableCollection<ContractTypeOption> ContractTypes { get; } = new();

    public ObservableCollection<FindingRowViewModel> Findings { get; } = new();
    public ObservableCollection<AnalyzedClause> Clauses { get; } = new();
    public ObservableCollection<AnalysisSummary> RecentAnalyses { get; } = new();

    [ObservableProperty] private ContractTypeOption? selectedContractType;
    [ObservableProperty] private string? currentFilePath;
    [ObservableProperty] private string documentText = string.Empty;
    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private string? statusMessage;
    [ObservableProperty] private FindingRowViewModel? selectedFinding;
    [ObservableProperty] private bool useAi;
    [ObservableProperty] private bool hasResult;
    [ObservableProperty] private int highlightStart;
    [ObservableProperty] private int highlightLength;
    [ObservableProperty] private AnalysisSummary? selectedRecent;

    public bool HasStatus => !string.IsNullOrEmpty(StatusMessage);
    public bool CanUseAi => _settings.Current.CanUseAi;
    public bool IsAiPlanLocked =>
        _planService is not null && !_planService.CanUse(PlanFeature.AnalyzeWithAi);
    public bool HasApiKey => !string.IsNullOrWhiteSpace(_settings.Current.OpenAiApiKey);
    public string AiConsentHint => CanUseAi
        ? IsAiPlanLocked
            ? L("Plan.RequiredPro", "Upgrade to a paid plan to use this feature.")
            : HasApiKey
                ? L("Analyze.AiHint.WithKey", "AI review uses the key and endpoint from Settings.")
                : L("Analyze.AiHint.NoKey", "Configure an API key in Settings to use AI review.")
        : L("Analyze.AiHint.ConsentRequired", "AI review is off until you grant consent in Settings.");
    public int FindingCount => Findings.Count;
    public string FindingCountText => Findings.Count == 1
        ? L("Analyze.FindingCount.One", "1 finding")
        : L("Analyze.FindingCount.Many", "{0} findings", Findings.Count);

    private readonly DraftEngine.App.Services.Profiles.IProfileService? _profileService;
    private readonly DraftEngine.App.Services.Localization.ILocalizationService _localization;

    /// <summary>Business profile sees the short not-legal-advice notice on this page.</summary>
    public bool ShowNotLegalAdviceNotice =>
        DraftEngine.App.Services.Profiles.ProfileFeatureMatrix.ShowsNotLegalAdviceNotice(_profileService?.Current);

    /// <summary>Localized Business notice.</summary>
    public string NotLegalAdviceText => _localization.GetString("Profile.Notice.NotLegalAdvice");

    public AnalyzeViewModel(
        IAnalysisService analysisService,
        IAppSettingsService settings,
        DraftEngine.App.Services.Profiles.IProfileService? profileService = null,
        DraftEngine.App.Services.Localization.ILocalizationService? localization = null,
        IPlanService? planService = null,
        IUpgradeDialogService? upgradeDialog = null)
    {
        _analysisService = analysisService ?? throw new ArgumentNullException(nameof(analysisService));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _profileService = profileService;
        _planService = planService;
        _upgradeDialog = upgradeDialog;
        _localization = localization
            ?? DraftEngine.App.Services.Localization.LocalizationSource.Current.Service
            ?? new DraftEngine.App.Services.Localization.LocalizationService();
        _settings.SettingsChanged += OnSettingsChanged;
        _localization.LanguageChanged += OnLanguageChanged;
        RefreshContractTypes();
    }

    /// <summary>Localized string; falls back to the English template when the key is absent.</summary>
    private string L(string key, string fallback, params object[] arguments)
    {
        var value = _localization.GetString(key, arguments);
        if (string.IsNullOrEmpty(value) || value == key || value == $"[{key}]")
        {
            return arguments.Length == 0
                ? fallback
                : string.Format(System.Globalization.CultureInfo.CurrentCulture, fallback, arguments);
        }

        return value;
    }

    private string ContractTypeName(string id, string key, string fallback) => L(key, fallback);

    private void RefreshContractTypes()
    {
        var selectedId = SelectedContractType?.Id;
        ContractTypes.Clear();
        foreach (var type in AllContractTypes)
        {
            if (_planService is not null && !_planService.CanUse(PlanFeature.Analyze, type.Id))
            {
                continue;
            }

            var key = type.Id == "Generic"
                ? "Analyze.ContractType.Generic"
                : $"Wizard.Type.{type.Id}.Name";
            ContractTypes.Add(new ContractTypeOption(
                type.Id,
                ContractTypeName(type.Id, key, type.DisplayName)));
        }

        SelectedContractType = ContractTypes.FirstOrDefault(option => option.Id == selectedId)
            ?? ContractTypes.FirstOrDefault();
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(PageTitle));
        OnPropertyChanged(nameof(AiConsentHint));
        OnPropertyChanged(nameof(FindingCountText));
        OnPropertyChanged(nameof(NotLegalAdviceText));
        RefreshContractTypes();
        RefreshFindingRows();
    }

    private void RefreshFindingRows()
    {
        if (Findings.Count == 0)
        {
            return;
        }

        var selected = SelectedFinding?.Finding;
        var rows = Findings.Select(row => new FindingRowViewModel(row.Finding, key => _localization.GetString(key))).ToList();
        Findings.Clear();
        foreach (var row in rows)
        {
            Findings.Add(row);
        }

        SelectedFinding = Findings.FirstOrDefault(row => ReferenceEquals(row.Finding, selected)) ?? Findings[0];
    }

    private void OnSettingsChanged()
    {
        OnPropertyChanged(nameof(CanUseAi));
        OnPropertyChanged(nameof(HasApiKey));
        OnPropertyChanged(nameof(AiConsentHint));
        OnPropertyChanged(nameof(IsAiPlanLocked));
        if (!CanUseAi)
        {
            UseAi = false;
        }
    }

    public async void OnNavigatedTo(object? parameter)
    {
        RefreshContractTypes();
        await ReloadRecentAsync();
        if (parameter is int analysisId && analysisId > 0)
        {
            await OpenAsync(analysisId);
        }
    }

    [RelayCommand]
    private async Task ChooseFileAsync()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = L("Analyze.Dialog.ChooseFileTitle", "Choose a contract to analyze"),
            Filter = L("Analyze.Dialog.ContractFilter", "Contracts (*.docx;*.pdf;*.txt)|*.docx;*.pdf;*.txt|DOCX (*.docx)|*.docx|PDF (*.pdf)|*.pdf|Text (*.txt)|*.txt")
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        CurrentFilePath = dialog.FileName;
        await AnalyzeAsync();
    }

    [RelayCommand]
    private async Task AnalyzeAsync()
    {
        if (string.IsNullOrWhiteSpace(CurrentFilePath) || IsBusy)
        {
            return;
        }

        if (!EnsurePlan(PlanFeature.Analyze, SelectedContractType?.Id))
        {
            return;
        }

        if (UseAi && !EnsurePlan(PlanFeature.AnalyzeWithAi, SelectedContractType?.Id))
        {
            return;
        }

        IsBusy = true;
        StatusMessage = null;
        try
        {
            var result = await _analysisService.AnalyzeFileAsync(
                CurrentFilePath,
                SelectedContractType?.Id,
                UseAi && CanUseAi);

            ApplyResult(result, await _analysisService.SaveAsync(result));
            StatusMessage = result.Statistics.AiUsed
                ? L("Analyze.Status.AiSaved", "Analysis saved. AI reviewed the document; {0} AI findings kept, {1} discarded as ungrounded.", result.Statistics.AiFindingsAccepted, result.Statistics.AiFindingsDiscarded)
                : L("Analyze.Status.SavedOffline", "Analysis saved. Deterministic checks completed offline.");
            if (result.Statistics.AiError is not null)
            {
                StatusMessage = result.Statistics.AiError;
            }

            await ReloadRecentAsync();
        }
        catch (DocumentImportException ex)
        {
            StatusMessage = ex.Message;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Contract analysis failed.");
            StatusMessage = L("Analyze.Status.AnalysisFailed", "The document could not be analyzed.");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ApplyResult(AnalysisResult result, int savedId)
    {
        _currentResult = result;
        Findings.Clear();
        Clauses.Clear();
        foreach (var finding in result.Findings)
        {
            Findings.Add(new FindingRowViewModel(finding, key => _localization.GetString(key)));
        }

        foreach (var clause in result.Clauses)
        {
            Clauses.Add(clause);
        }

        DocumentText = result.Document.Text;
        SelectedFinding = Findings.FirstOrDefault();
        HasResult = true;
        OnPropertyChanged(nameof(FindingCount));
        OnPropertyChanged(nameof(FindingCountText));
    }

    partial void OnSelectedFindingChanged(FindingRowViewModel? value)
    {
        if (value is null)
        {
            HighlightStart = 0;
            HighlightLength = 0;
            return;
        }

        HighlightStart = Math.Max(0, value.Finding.StartOffset);
        HighlightLength = string.IsNullOrEmpty(value.Quote) ? 0 : value.Quote.Length;
        if (HighlightStart + HighlightLength > DocumentText.Length)
        {
            HighlightLength = Math.Max(0, DocumentText.Length - HighlightStart);
        }

        OnPropertyChanged(nameof(HighlightStart));
        OnPropertyChanged(nameof(HighlightLength));
    }

    [RelayCommand]
    private async Task ExportReportAsync(string? format)
    {
        if (_currentResult is null)
        {
            return;
        }

        if (!EnsurePlan(PlanFeature.ExportAnalysisReport))
        {
            return;
        }

        var isPdf = string.Equals(format, "pdf", StringComparison.OrdinalIgnoreCase);
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = L("Analyze.Dialog.ExportReportTitle", "Export review report"),
            Filter = isPdf
                ? L("Analyze.Dialog.PdfFilter", "PDF (*.pdf)|*.pdf")
                : L("Analyze.Dialog.DocxFilter", "Word document (*.docx)|*.docx"),
            DefaultExt = isPdf ? ".pdf" : ".docx",
            FileName = $"review-{Path.GetFileNameWithoutExtension(_currentResult.Document.FileName)}.{(isPdf ? "pdf" : "docx")}"
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            var builder = new AnalysisReportBuilder();
            if (isPdf)
            {
                await builder.BuildPdfAsync(_currentResult, dialog.FileName);
            }
            else
            {
                await builder.BuildDocxAsync(_currentResult, dialog.FileName);
            }

            StatusMessage = L("Analyze.Status.ReportExported", "Review report exported. It includes the legal-review disclaimer.");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Review report export failed.");
            StatusMessage = L("Analyze.Status.ReportExportFailed", "The report could not be exported.");
        }
    }

    [RelayCommand]
    private void CopySuggestedFix()
    {
        if (SelectedFinding is null || string.IsNullOrWhiteSpace(SelectedFinding.SuggestedFix))
        {
            return;
        }

        try
        {
            Clipboard.SetText(SelectedFinding.SuggestedFix);
            StatusMessage = L("Analyze.Status.FixCopied", "Suggested fix copied to the clipboard.");
        }
        catch (Exception)
        {
            StatusMessage = L("Common.ClipboardUnavailable", "The clipboard is unavailable.");
        }
    }

    [RelayCommand]
    private async Task OpenRecentAsync(AnalysisSummary? summary)
    {
        if (summary is not null)
        {
            await OpenAsync(summary.Id);
        }
    }

    private async Task OpenAsync(int id)
    {
        var result = await _analysisService.LoadAsync(id);
        if (result is null)
        {
            StatusMessage = L("Analyze.Status.OpenFailed", "That analysis could not be opened.");
            return;
        }

        ApplyResult(result, id);
        SelectedContractType = ContractTypes.FirstOrDefault(type => type.Id == result.Playbook.ContractType)
            ?? ContractTypes.FirstOrDefault();
        CurrentFilePath = result.Document.FileName;
        StatusMessage = L("Analyze.Status.Opened", "Saved analysis opened.");
    }

    [RelayCommand]
    private async Task ArchiveCurrentAsync()
    {
        if (SelectedRecent is null)
        {
            StatusMessage = L("Analyze.Status.ChooseToArchive", "Choose a saved analysis to archive.");
            return;
        }

        await _analysisService.ArchiveAsync(SelectedRecent.Id);
        await ReloadRecentAsync();
        StatusMessage = L("Analyze.Status.Archived", "Analysis archived. It remains in the database.");
    }

    private async Task ReloadRecentAsync()
    {
        var summaries = await _analysisService.ListAsync(includeArchived: true);
        RecentAnalyses.Clear();
        foreach (var summary in summaries)
        {
            RecentAnalyses.Add(summary);
        }
    }

    private bool EnsurePlan(PlanFeature feature, string? scope = null)
    {
        if (_planService is null || _planService.CanUse(feature, scope))
        {
            return true;
        }

        _upgradeDialog?.Show(feature, _planService.State);
        return false;
    }

    /// <summary>Refresh button on the saved-analyses card: reloads the list from the database.</summary>
    [RelayCommand]
    private async Task RefreshRecentAsync() => await ReloadRecentAsync();
}

public sealed record ContractTypeOption(string Id, string DisplayName);
