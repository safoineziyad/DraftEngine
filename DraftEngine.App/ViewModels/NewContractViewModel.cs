using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DraftEngine.App.Services;
using DraftEngine.App.Services.Localization;
using DraftEngine.App.Services.Licensing;
using DraftEngine.App.Services.Profiles;
using DraftEngine.App.Services.Settings;
using DraftEngine.App.ViewModels.NewContract;
using DraftEngine.Core.Interfaces;
using DraftEngine.Core.Licensing;
using DraftEngine.Core.Models.ContractTypes;

namespace DraftEngine.App.ViewModels;

/// <summary>
/// View model for the 4-step New Contract wizard: contract type, intake form,
/// clause selection and review/generate.
/// </summary>
public partial class NewContractViewModel : ObservableObject, INavigationAware
{
    /// <summary>The registry definition for the current selection (Mutual NDA before step 1).</summary>
    private ContractTypeDefinition SelectedDefinition =>
        SelectedContractType?.Definition ?? _contractTypeRegistry.GetById(ContractTypeRegistry.MutualNdaId);

    // The local user id used until authentication is available (single-user desktop app).
    private const int CurrentUserId = 1;

    // Draft key used to persist the in-progress wizard across navigation.
    private const string NewContractDraftKey = "new-contract";

    private readonly IContractService _contractService;
    private readonly IClauseService _clauseService;
    private readonly IFieldService _fieldService;
    private readonly INavigationService _navigation;
    private readonly IWizardDialogService _dialogs;
    private readonly IAppSettingsService _appSettings;
    private readonly IWizardDraftService _drafts;
    private readonly IContractTypeRegistry _contractTypeRegistry;
    private readonly ILocalizationService _localization;
    private readonly IProfileService? _profileService;
    private readonly IPlanService? _planService;
    private readonly IUpgradeDialogService? _upgradeDialog;

    /// <summary>Business profile sees the short not-legal-advice notice on this page.</summary>
    public bool ShowNotLegalAdviceNotice =>
        ProfileFeatureMatrix.ShowsNotLegalAdviceNotice(_profileService?.Current);

    /// <summary>Localized Business notice.</summary>
    public string NotLegalAdviceText => _localization.GetString("Profile.Notice.NotLegalAdvice");

    /// <summary>Warns Arabic UI users that generated contract templates are currently English-only.</summary>
    public bool ShowArabicEnglishOnlyNotice =>
        string.Equals(_localization.Culture.TwoLetterISOLanguageName, "ar", StringComparison.OrdinalIgnoreCase);

    /// <summary>Warning text shown when the active UI culture is Arabic.</summary>
    public string ArabicEnglishOnlyNoticeText =>
        _localization.GetString("Wizard.ArabicEnglishNotice");

    private bool _clausesLoaded;

    /// <summary>The page title shown in the view header.</summary>
    public string PageTitle => _localization.GetString("Wizard.PageTitle");

    /// <summary>The current wizard step (1-4).</summary>
    [ObservableProperty] private int _currentStep = 1;

    /// <summary>Whether a contract is currently being generated.</summary>
    [ObservableProperty] private bool _isBusy;

    /// <summary>Whether the clause library is being loaded for step 3.</summary>
    [ObservableProperty] private bool _isLoadingClauses;

    /// <summary>The contract type selected on step 1.</summary>
    [ObservableProperty] private ContractTypeOptionViewModel? _selectedContractType;

    /// <summary>How many clauses are currently checked on step 3.</summary>
    [ObservableProperty] private int _selectedClauseCount;

    /// <summary>How many clauses were offered on step 3.</summary>
    [ObservableProperty] private int _totalClauseCount;

    /// <summary>Whether AI polish should be applied during generation.</summary>
    [ObservableProperty] private bool _useAiPolish;

    /// <summary>Non-sensitive status text when draft persistence fails.</summary>
    [ObservableProperty] private string? _draftErrorMessage;
    public bool HasDraftError => !string.IsNullOrWhiteSpace(DraftErrorMessage);

    /// <summary>The contract type cards shown on step 1.</summary>
    public ObservableCollection<ContractTypeOptionViewModel> ContractTypes { get; } = new();

    /// <summary>The dynamic intake fields shown on step 2.</summary>
    public ObservableCollection<IntakeFieldViewModel> IntakeFields { get; } = new();

    /// <summary>The clause checklist grouped by category, shown on step 3.</summary>
    public ObservableCollection<ClauseCategoryGroupViewModel> ClauseGroups { get; } = new();

    /// <summary>The step indicator entries shown above the wizard content.</summary>
    public ObservableCollection<WizardStepViewModel> Steps { get; } = new();

    /// <summary>The label/value rows of the step 4 review summary.</summary>
    public ObservableCollection<SummaryItemViewModel> SummaryItems { get; } = new();

    /// <summary>Shows the step 1 panel.</summary>
    public bool IsStep1Visible => CurrentStep == 1;

    /// <summary>Shows the step 2 panel.</summary>
    public bool IsStep2Visible => CurrentStep == 2;

    /// <summary>Shows the step 3 panel.</summary>
    public bool IsStep3Visible => CurrentStep == 3;

    /// <summary>Shows the step 4 panel.</summary>
    public bool IsStep4Visible => CurrentStep == 4;

    /// <summary>Shows the Back button (hidden on step 1).</summary>
    public bool IsBackVisible => CurrentStep > 1;

    /// <summary>Shows the Next button (hidden on the last step).</summary>
    public bool IsNextVisible => CurrentStep < 4;

    /// <summary>Shows the Generate button (step 4 only).</summary>
    public bool IsGenerateVisible => CurrentStep == 4;

    /// <summary>The text of the generate button ("Generating…" while busy).</summary>
    public string GenerateButtonText =>
        _localization.GetString(IsBusy ? "Wizard.Generating" : "Wizard.Generate");
    public string SelectedClauseCountText => _localization.GetString(
        SelectedClauseCount == 1 ? "Wizard.SelectedClauses.One" : "Wizard.SelectedClauses.Other",
        SelectedClauseCount,
        TotalClauseCount);
    public string SummaryClauseCountText =>
        _localization.GetString("Wizard.SummaryClausesSelected", SelectedClauseCount);
    public string BackAutomationName => _localization.GetString("Wizard.BackAutomation");
    public string NextAutomationName => _localization.GetString("Wizard.NextAutomation");
    public string AiPolishAutomationName => _localization.GetString("Wizard.AiPolishAutomation");
    public bool IsAiPolishLocked =>
        _planService is not null && !_planService.CanUse(PlanFeature.AiPolish);

    /// <summary>Navigates to Settings to manage default country and jurisdiction preferences.</summary>
    [RelayCommand]
    private void GoToSettings() => _navigation.Navigate("settings");

    /// <summary>Creates the wizard view model and prepares a fresh wizard state.</summary>
    public NewContractViewModel(
        IContractService contractService,
        IClauseService clauseService,
        IFieldService fieldService,
        INavigationService navigation,
        IWizardDialogService dialogs,
        IAppSettingsService appSettings,
        IWizardDraftService drafts,
        IContractTypeRegistry? contractTypeRegistry = null,
        ILocalizationService? localization = null,
        IProfileService? profileService = null,
        IPlanService? planService = null,
        IUpgradeDialogService? upgradeDialog = null)
    {
        _profileService = profileService;
        _planService = planService;
        _upgradeDialog = upgradeDialog;
        _contractService = contractService;
        _clauseService = clauseService;
        _fieldService = fieldService;
        _navigation = navigation;
        _dialogs = dialogs;
        _appSettings = appSettings;
        _drafts = drafts ?? throw new ArgumentNullException(nameof(drafts));
        _contractTypeRegistry = contractTypeRegistry ?? ContractTypeRegistry.Instance;
        _localization = localization ?? LocalizationSource.Current.Service ?? new LocalizationService();

        Steps.Add(new WizardStepViewModel(1, "Wizard.Step.Type", _localization));
        Steps.Add(new WizardStepViewModel(2, "Wizard.Step.Details", _localization));
        Steps.Add(new WizardStepViewModel(3, "Wizard.Step.Clauses", _localization));
        Steps.Add(new WizardStepViewModel(4, "Wizard.Step.Review", _localization));

        BuildContractTypes();
        BuildIntakeFields();
        UpdateStepVisibility();
        UpdateStepIndicators();

        // The wizard is a singleton page: when navigated away, persist the draft;
        // when navigated to, load the saved draft instead of always resetting.
        _navigation.CurrentViewModelChanged += OnPageChanged;
        _localization.LanguageChanged += OnLanguageChanged;
    }

    /// <summary>Selects an available contract type card on step 1.</summary>
    [RelayCommand]
    private void SelectContractType(ContractTypeOptionViewModel? option)
    {
        if (option is null || !option.IsAvailable)
        {
            return;
        }

        if (_planService is not null &&
            !_planService.CanUse(PlanFeature.ContractType, option.Id))
        {
            _upgradeDialog?.Show(PlanFeature.ContractType, _planService.State);
            return;
        }

        foreach (var type in ContractTypes)
        {
            type.IsSelected = ReferenceEquals(type, option);
        }

        SelectedContractType = option;
    }

    /// <summary>Advances the wizard one step (loads clauses when entering step 3, builds the summary for step 4).</summary>
    [RelayCommand(CanExecute = nameof(CanGoNext))]
    private async Task NextAsync()
    {
        if (CurrentStep == 2)
        {
            if (_clausesLoaded)
            {
                RefreshClausePreviews();
            }
            else
            {
                await LoadClausesAsync();
            }
        }
        else if (CurrentStep == 3)
        {
            BuildSummary();
        }

        CurrentStep++;
    }

    /// <summary>Goes back one step.</summary>
    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private void Back() => CurrentStep--;

    private bool CanGoNext() => !IsBusy && CurrentStep switch
    {
        1 => SelectedContractType is not null,
        2 => IntakeFields.Count > 0 && IntakeFields.All(field => field.IsValid),
        3 => SelectedClauseCount > 0,
        _ => false
    };

    private bool CanGoBack() => !IsBusy && CurrentStep > 1;

    private void RefreshCommands()
    {
        NextCommand.NotifyCanExecuteChanged();
        BackCommand.NotifyCanExecuteChanged();
        GenerateCommand.NotifyCanExecuteChanged();
        DiscardDraftCommand.NotifyCanExecuteChanged();
    }

    /// <inheritdoc cref="INavigationAware" />
    public void OnNavigatedTo(object? parameter)
    {
        BuildContractTypes();
        OnPropertyChanged(nameof(IsAiPolishLocked));
        ActivateWizard();
    }

    private void OnPageChanged(object? viewModel)
    {
        if (ReferenceEquals(viewModel, this))
        {
            ActivateWizard();
        }
        else if (_isActive)
        {
            _isActive = false;
            _ = SaveDraftWhenLeavingAsync();
        }
    }

    private void ResetWizard()
    {
        IsBusy = false;
        IsLoadingClauses = false;
        CurrentStep = 1;
        SelectedContractType = null;
        foreach (var type in ContractTypes)
        {
            type.IsSelected = false;
        }

        BuildIntakeFields();
        ClauseGroups.Clear();
        SummaryItems.Clear();
        _clausesLoaded = false;
        SelectedClauseCount = 0;
        TotalClauseCount = 0;
        UseAiPolish = false;
    }

    private void BuildContractTypes()
    {
        ContractTypes.Clear();
        foreach (var definition in _contractTypeRegistry.All)
        {
            ContractTypes.Add(new ContractTypeOptionViewModel(
                definition,
                isAvailable: true,
                _localization,
                isPlanLocked: _planService is not null &&
                    !_planService.CanUse(PlanFeature.ContractType, definition.Id)));
        }
    }

    partial void OnUseAiPolishChanged(bool value)
    {
        if (value && _planService is not null &&
            !_planService.CanUse(PlanFeature.AiPolish))
        {
            UseAiPolish = false;
            _upgradeDialog?.Show(PlanFeature.AiPolish, _planService.State);
        }
    }

    private void BuildIntakeFields()
    {
        IntakeFields.Clear();

        // Contract defaults come from the Settings page. This method runs from the
        // constructor *and* from ResetWizard (on every navigation), so the latest saved
        // defaults are applied every time the wizard opens (A3).
        var termMonths = _appSettings.Current.DefaultTermMonths.ToString(CultureInfo.InvariantCulture);
        var definition = SelectedDefinition;

        // The registry is the single source of truth for which fields a type asks for and
        // which placeholder keys they map to; the wizard only adapts them to input kinds.
        foreach (var intake in definition.IntakeFields)
        {
            var field = BuildIntakeField(intake, termMonths, _localization);
            field.PropertyChanged += OnIntakeFieldChanged;
            IntakeFields.Add(field);
        }
    }

    private IntakeFieldViewModel BuildIntakeField(
        ContractTypeIntakeField intake,
        string termMonths,
        ILocalizationService localization)
    {
        var kind = intake.Kind switch
        {
            "Date" => IntakeFieldKind.Date,
            "Choice" => IntakeFieldKind.Choice,
            "Number" => IntakeFieldKind.Number,
            "Jurisdiction" => IntakeFieldKind.Jurisdiction,
            "Country" => IntakeFieldKind.Country,
            _ => IntakeFieldKind.Text
        };

        var choices = intake.Choices;
        var defaultValue = intake.DefaultValue;
        var defaultDate = kind == IntakeFieldKind.Date ? DateTime.Today : (DateTime?)null;

        if (string.Equals(intake.DefaultValueKey, "DefaultTermMonths", StringComparison.OrdinalIgnoreCase))
        {
            defaultValue = termMonths;
        }

        var settings = _appSettings.Current;
        return new IntakeFieldViewModel(
            intake.Key,
            intake.Label,
            kind,
            intake.Required,
            choices,
            defaultValue,
            defaultDate,
            localization,
            defaultCountryCode: settings.DefaultGoverningLawCountry,
            defaultSubdivision: settings.DefaultGoverningLawSubdivision,
            recentCountryCodes: settings.RecentCountryCodes,
            customCountries: settings.CustomCountries);
    }

    private void OnIntakeFieldChanged(object? sender, PropertyChangedEventArgs e)
    {
        RefreshCommands();
        QueueDraftSave();
    }

    /// <summary>The intake answers keyed by stable field key (used for ContractField rows and placeholder substitution).</summary>
    internal Dictionary<string, string> GetFieldValues() =>
        IntakeFields.ToDictionary(field => field.Key, field => field.EffectiveValue, StringComparer.OrdinalIgnoreCase);

    internal string FieldValue(string key) =>
        IntakeFields.FirstOrDefault(field => string.Equals(field.Key, key, StringComparison.OrdinalIgnoreCase))?
            .EffectiveValue ?? string.Empty;

    private void UpdateStepVisibility()
    {
        OnPropertyChanged(nameof(IsStep1Visible));
        OnPropertyChanged(nameof(IsStep2Visible));
        OnPropertyChanged(nameof(IsStep3Visible));
        OnPropertyChanged(nameof(IsStep4Visible));
        OnPropertyChanged(nameof(IsBackVisible));
        OnPropertyChanged(nameof(IsNextVisible));
        OnPropertyChanged(nameof(IsGenerateVisible));
    }

    private void UpdateStepIndicators()
    {
        foreach (var step in Steps)
        {
            step.IsCurrent = step.Index == CurrentStep;
            step.IsCompleted = step.Index < CurrentStep;
            step.IsBeforeCurrent = step.Index < CurrentStep;
        }
    }

    partial void OnCurrentStepChanged(int value)
    {
        UpdateStepVisibility();
        UpdateStepIndicators();
        RefreshCommands();
        QueueDraftSave();
    }

    partial void OnSelectedContractTypeChanged(ContractTypeOptionViewModel? value)
    {
        // Rebuild intake fields when contract type changes (before moving to step 2)
        BuildIntakeFields();
        RefreshCommands();
        QueueDraftSave();
    }

    partial void OnSelectedClauseCountChanged(int value)
    {
        OnPropertyChanged(nameof(SelectedClauseCountText));
        OnPropertyChanged(nameof(SummaryClauseCountText));
        RefreshCommands();
    }

    partial void OnTotalClauseCountChanged(int value) =>
        OnPropertyChanged(nameof(SelectedClauseCountText));

    partial void OnIsBusyChanged(bool value)
    {
        RefreshCommands();
        OnPropertyChanged(nameof(GenerateButtonText));
    }

    partial void OnDraftErrorMessageChanged(string? value) => OnPropertyChanged(nameof(HasDraftError));

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(PageTitle));
        OnPropertyChanged(nameof(GenerateButtonText));
        OnPropertyChanged(nameof(SelectedClauseCountText));
        OnPropertyChanged(nameof(SummaryClauseCountText));
        OnPropertyChanged(nameof(BackAutomationName));
        OnPropertyChanged(nameof(NextAutomationName));
        OnPropertyChanged(nameof(AiPolishAutomationName));
        OnPropertyChanged(nameof(ShowArabicEnglishOnlyNotice));
        OnPropertyChanged(nameof(ArabicEnglishOnlyNoticeText));
        OnPropertyChanged(nameof(NotLegalAdviceText));

        foreach (var step in Steps)
        {
            step.RefreshLocalization();
        }

        foreach (var type in ContractTypes)
        {
            type.RefreshLocalization();
        }

        foreach (var field in IntakeFields)
        {
            field.RefreshLocalization();
        }

        foreach (var group in ClauseGroups)
        {
            group.RefreshLocalization();
            foreach (var clause in group.Clauses)
            {
                clause.RefreshLocalization();
            }
        }

        if (CurrentStep == 4)
        {
            BuildSummary();
        }
    }
}
