using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DraftEngine.App.Services;
using DraftEngine.App.Services.Licensing;
using DraftEngine.Core.Interfaces;
using DraftEngine.Core.Licensing;
using DraftEngine.Core.Models;
using DraftEngine.Core.Models.ContractTypes;
using Serilog;

namespace DraftEngine.App.ViewModels;

/// <summary>
/// View model for the clause manager page: lists system and user clauses and allows
/// user clauses to be created, edited, duplicated and archived.
/// </summary>
public partial class ClauseManagerViewModel : ObservableObject, INavigationAware
{
    private const int CurrentUserId = 1;
    // Internal filter token (also accepted as a raw value by tests and callers).
    // The displayed label is localized through Clause.Filter.All.
    private const string AllFilter = "All";
    private readonly IClauseManagementService _clauseService;
    private readonly IPlanService? _planService;
    private readonly IUpgradeDialogService? _upgradeDialog;
    private readonly DraftEngine.App.Services.Localization.ILocalizationService? _localization;
    private readonly List<Clause> _allClauses = new();
    private int _loadVersion;

    public string PageTitle =>
        DraftEngine.App.Services.Localization.LocalizationSource.Current.Service?.GetString("Clause.PageTitle")
        ?? "Clause Manager";

    private static string L(string key, string fallback) =>
        DraftEngine.App.Services.Localization.LocalizationSource.Current.Service?.GetString(key) ?? fallback;

    private static string L(string key, string fallback, params object[] arguments) =>
        DraftEngine.App.Services.Localization.LocalizationSource.Current.Service?.GetString(key, arguments)
        ?? string.Format(System.Globalization.CultureInfo.CurrentCulture, fallback, arguments);
    public ObservableCollection<Clause> Clauses { get; } = new();
    public ObservableCollection<SelectOption> ContractTypes { get; } = new();
    public ObservableCollection<string> CategoryFilters { get; } = new();
    public ObservableCollection<string> SourceFilters { get; } = new();

    [ObservableProperty]
    private string selectedContractType = ContractTypeRegistry.GetById(ContractTypeRegistry.MutualNdaId).DisplayName;

    [ObservableProperty]
    private string selectedCategoryFilter = AllFilter;

    [ObservableProperty]
    private string selectedSourceFilter = AllFilter;

    [ObservableProperty]
    private Clause? selectedClause;

    [ObservableProperty]
    private bool isEditMode;

    [ObservableProperty]
    private bool isLoading;

    [ObservableProperty]
    private string? errorMessage;

    [ObservableProperty]
    private string? placeholderWarning;

    public bool IsReadOnly =>
        _planService is not null && !_planService.CanUse(PlanFeature.ClauseManagerWrite);
    public bool CanSave => !IsReadOnly && IsEditMode && SelectedClause is { Source: "User" };
    public bool CanEditSelected => !IsReadOnly && SelectedClause is { Source: "User" } && !SelectedClause.IsArchived;
    public bool CanDuplicateSelected => !IsReadOnly && SelectedClause is not null;
    public bool CanArchiveSelected => !IsReadOnly && SelectedClause is { Source: "User", IsArchived: false };
    public bool HasError => ErrorMessage is not null;
    public bool HasNoClauses => Clauses.Count == 0;
    public bool HasPlaceholderWarning => PlaceholderWarning is not null;

    public ClauseManagerViewModel(
        IClauseManagementService clauseService,
        DraftEngine.App.Services.Localization.ILocalizationService? localization = null,
        IPlanService? planService = null,
        IUpgradeDialogService? upgradeDialog = null)
    {
        _clauseService = clauseService ?? throw new ArgumentNullException(nameof(clauseService));
        _localization = localization ?? DraftEngine.App.Services.Localization.LocalizationSource.Current.Service;
        _planService = planService;
        _upgradeDialog = upgradeDialog;
        BuildFilterLists();
        BuildContractTypes();
        if (_localization is not null)
        {
            _localization.LanguageChanged += OnLanguageChanged;
        }
    }

    private static string AllLabel => L("Clause.Filter.All", AllFilter);

    private static bool IsAllFilter(string? filter) =>
        string.Equals(filter, AllFilter, StringComparison.OrdinalIgnoreCase)
        || string.Equals(filter, AllLabel, StringComparison.OrdinalIgnoreCase);

    /// <summary>Maps a displayed or raw source filter label back to its stored source value.</summary>
    private static string SourceToken(string? filter)
    {
        if (IsAllFilter(filter)) return AllFilter;
        if (string.Equals(filter, "System", StringComparison.OrdinalIgnoreCase)
            || string.Equals(filter, L("Clause.Source.System", "System"), StringComparison.OrdinalIgnoreCase))
        {
            return "System";
        }

        if (string.Equals(filter, "User", StringComparison.OrdinalIgnoreCase)
            || string.Equals(filter, L("Clause.Source.User", "User"), StringComparison.OrdinalIgnoreCase))
        {
            return "User";
        }

        return filter ?? AllFilter;
    }

    private static string SourceLabel(string token) => token switch
    {
        AllFilter => AllLabel,
        "System" => L("Clause.Source.System", "System"),
        _ => L("Clause.Source.User", "User")
    };

    private void BuildFilterLists()
    {
        CategoryFilters.Clear();
        CategoryFilters.Add(AllLabel);
        SourceFilters.Clear();
        SourceFilters.Add(AllLabel);
        SourceFilters.Add(L("Clause.Source.System", "System"));
        SourceFilters.Add(L("Clause.Source.User", "User"));
        SelectedCategoryFilter = AllLabel;
        SelectedSourceFilter = AllLabel;
    }

    private void BuildContractTypes()
    {
        ContractTypes.Clear();
        foreach (var type in ContractTypeRegistry.All)
        {
            var key = $"Wizard.Type.{type.Id}.Name";
            var value = _localization?.GetString(key);
            if (string.IsNullOrWhiteSpace(value) || value == key || value == $"[{key}]")
            {
                value = L(key, type.DisplayName);
            }

            if (string.IsNullOrWhiteSpace(value) || value == key || value == $"[{key}]")
            {
                value = type.DisplayName;
            }

            ContractTypes.Add(new SelectOption(type.DisplayName, value));
        }
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        BuildContractTypes();
        var category = SelectedCategoryFilter;
        var sourceToken = SourceToken(SelectedSourceFilter);

        if (CategoryFilters.Count > 0)
        {
            CategoryFilters[0] = AllLabel;
        }

        SourceFilters.Clear();
        SourceFilters.Add(AllLabel);
        SourceFilters.Add(L("Clause.Source.System", "System"));
        SourceFilters.Add(L("Clause.Source.User", "User"));

        SelectedCategoryFilter = IsAllFilter(category) || !CategoryFilters.Contains(category) ? AllLabel : category;
        SelectedSourceFilter = SourceLabel(sourceToken);
        OnPropertyChanged(nameof(PageTitle));
    }

    public void OnNavigatedTo(object? parameter)
    {
        OnPropertyChanged(nameof(IsReadOnly));
        OnPropertyChanged(nameof(CanSave));
        OnPropertyChanged(nameof(CanEditSelected));
        OnPropertyChanged(nameof(CanDuplicateSelected));
        OnPropertyChanged(nameof(CanArchiveSelected));
        _ = LoadAsync();
    }

    partial void OnSelectedContractTypeChanged(string value)
    {
        SelectedCategoryFilter = AllLabel;
        _ = LoadAsync();
    }

    partial void OnSelectedCategoryFilterChanged(string value) => RefreshVisibleClauses();

    partial void OnSelectedSourceFilterChanged(string value) => RefreshVisibleClauses();

    partial void OnSelectedClauseChanged(Clause? value)
    {
        OnPropertyChanged(nameof(CanSave));
        OnPropertyChanged(nameof(CanEditSelected));
        OnPropertyChanged(nameof(CanDuplicateSelected));
        OnPropertyChanged(nameof(CanArchiveSelected));
    }

    partial void OnIsEditModeChanged(bool value) => OnPropertyChanged(nameof(CanSave));

    partial void OnErrorMessageChanged(string? value) => OnPropertyChanged(nameof(HasError));

    partial void OnPlaceholderWarningChanged(string? value) => OnPropertyChanged(nameof(HasPlaceholderWarning));

    [RelayCommand]
    private async Task LoadAsync()
    {
        var loadVersion = ++_loadVersion;
        IsLoading = true;
        ErrorMessage = null;
        try
        {
            var clauses = await _clauseService.GetClausesAsync(SelectedContractType) ?? new List<Clause>();
            if (loadVersion != _loadVersion) return;
            _allClauses.Clear();
            _allClauses.AddRange(clauses.OrderBy(clause => clause.SortOrder));
            UpdateCategoryFilters();
            RefreshVisibleClauses();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to load clauses.");
            ErrorMessage = L("Audit.ClauseLoadError", "We couldn't load clauses. Please try again.");
        }
        finally
        {
            if (loadVersion == _loadVersion)
                IsLoading = false;
        }
    }

    [RelayCommand]
    private void NewClause()
    {
        if (!EnsurePlan()) return;

        SelectedClause = new Clause
        {
            ContractType = ContractTypeRegistry.GetByDisplayName(SelectedContractType).Id,
            Source = "User",
            OwnerUserId = CurrentUserId,
            IsSystem = false,
            IsUserDefined = true
        };
        PlaceholderWarning = null;
        IsEditMode = true;
    }

    [RelayCommand]
    private void EditClause(Clause? clause)
    {
        if (!EnsurePlan()) return;
        if (clause is not { Source: "User", IsArchived: false }) return;
        SelectedClause = clause.Clone();
        PlaceholderWarning = null;
        IsEditMode = true;
    }

    [RelayCommand]
    private async Task DuplicateClauseAsync(Clause? clause)
    {
        if (!EnsurePlan()) return;
        if (clause is null) return;

        try
        {
            IsLoading = true;
            ErrorMessage = null;
            await _clauseService.DuplicateClauseAsync(
                clause.Id, ContractTypeRegistry.GetByDisplayName(SelectedContractType).Id);
            SelectedClause = null;
            IsEditMode = false;
            await LoadAsync();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to duplicate clause {ClauseId}.", clause.Id);
            ErrorMessage = L("Audit.ClauseDuplicateError", "We couldn't duplicate the clause. Please try again.");
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task ArchiveClauseAsync(Clause? clause)
    {
        if (!EnsurePlan()) return;
        if (clause is not { Source: "User", IsArchived: false }) return;

        var confirm = MessageBox.Show(
            L("Audit.ClauseArchiveConfirm", "Archive \"{0}\"? This hides it from clause selection.", clause.Title),
            L("Audit.ClauseArchiveTitle", "Archive clause"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        if (confirm != MessageBoxResult.Yes) return;

        try
        {
            IsLoading = true;
            ErrorMessage = null;
            await _clauseService.ArchiveUserClauseAsync(clause.Id);
            SelectedClause = null;
            await LoadAsync();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to archive clause {ClauseId}.", clause.Id);
            ErrorMessage = L("Audit.ClauseArchiveError", "We couldn't archive the clause. Please try again.");
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (!EnsurePlan()) return;
        var clause = SelectedClause;
        if (clause is null || !CanSave) return;

        if (string.IsNullOrWhiteSpace(clause.Title) || string.IsNullOrWhiteSpace(clause.BodyTemplate))
        {
            MessageBox.Show(
                L("Audit.ClauseMissingTitleBody", "Please enter a clause title and body template."),
                PageTitle,
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        var (isValid, unknownKeys) = await _clauseService.ValidatePlaceholdersAsync(clause.BodyTemplate);
        if (!isValid)
        {
            var joinedKeys = string.Join(", ", unknownKeys);
            PlaceholderWarning = L(
                "Audit.ClauseUnknownPlaceholders",
                "Unknown placeholder(s): {0}. These won't be resolved when drafting.",
                joinedKeys);
            var proceed = MessageBox.Show(
                $"{PlaceholderWarning}\n\n{L("Audit.ClauseContinueAnyway", "Continue anyway?")}",
                L("Audit.ClauseUnknownPlaceholdersTitle", "Unknown placeholders"),
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (proceed != MessageBoxResult.Yes) return;
        }
        else
        {
            PlaceholderWarning = null;
        }

        try
        {
            IsLoading = true;
            ErrorMessage = null;
            if (clause.Id == 0)
                await _clauseService.CreateUserClauseAsync(
                    ContractTypeRegistry.GetByDisplayName(SelectedContractType).Id, clause);
            else
                await _clauseService.UpdateUserClauseAsync(clause.Id, clause);

            SelectedClause = null;
            IsEditMode = false;
            await LoadAsync();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to save clause.");
            ErrorMessage = L("Audit.ClauseSaveError", "We couldn't save the clause. Please try again.");
        }
        finally
        {
            IsLoading = false;
        }
    }

    private bool EnsurePlan()
    {
        if (_planService is null || _planService.CanUse(PlanFeature.ClauseManagerWrite))
        {
            return true;
        }

        _upgradeDialog?.Show(PlanFeature.ClauseManagerWrite, _planService.State);
        return false;
    }

    [RelayCommand]
    private void CancelEdit()
    {
        SelectedClause = null;
        IsEditMode = false;
        PlaceholderWarning = null;
        ErrorMessage = null;
    }

    private void UpdateCategoryFilters()
    {
        var selected = SelectedCategoryFilter;
        CategoryFilters.Clear();
        CategoryFilters.Add(AllLabel);
        foreach (var category in _allClauses.Select(clause => clause.Category)
                     .Where(category => !string.IsNullOrWhiteSpace(category))
                     .Distinct(StringComparer.OrdinalIgnoreCase)
                     .OrderBy(category => category, StringComparer.OrdinalIgnoreCase))
        {
            CategoryFilters.Add(category);
        }

        SelectedCategoryFilter = IsAllFilter(selected) || !CategoryFilters.Contains(selected) ? AllLabel : selected;
    }

    private void RefreshVisibleClauses()
    {
        var sourceToken = SourceToken(SelectedSourceFilter);
        var visible = _allClauses.Where(clause =>
            (IsAllFilter(SelectedCategoryFilter) ||
             string.Equals(clause.Category, SelectedCategoryFilter, StringComparison.OrdinalIgnoreCase)) &&
            (IsAllFilter(SelectedSourceFilter) ||
             string.Equals(clause.Source, sourceToken, StringComparison.OrdinalIgnoreCase)));
        Clauses.Clear();
        foreach (var clause in visible)
            Clauses.Add(clause);
        OnPropertyChanged(nameof(HasNoClauses));
    }
}

public static class ClauseExtensions
{
    /// <summary>Produces a shallow copy of a clause for editing without mutating the original.</summary>
    public static Clause Clone(this Clause source) => new()
    {
        Id = source.Id,
        ContractType = source.ContractType,
        Category = source.Category,
        Title = source.Title,
        BodyTemplate = source.BodyTemplate,
        IsOptional = source.IsOptional,
        IsDefaultSelected = source.IsDefaultSelected,
        SortOrder = source.SortOrder,
        Source = source.Source,
        OwnerUserId = source.OwnerUserId,
        IsArchived = source.IsArchived,
        IsSystem = source.IsSystem,
        IsUserDefined = source.IsUserDefined
    };
}
