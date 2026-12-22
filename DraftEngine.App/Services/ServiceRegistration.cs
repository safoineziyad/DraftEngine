using DraftEngine.AI.Services;
using DraftEngine.App.Configuration;
using DraftEngine.App.Services.Backup;
using DraftEngine.App.Services.Localization;
using DraftEngine.App.Services.Licensing;
using DraftEngine.App.Services.Privacy;
using DraftEngine.App.Themes;
using DraftEngine.App.ViewModels;
using DraftEngine.Core.Interfaces;
using DraftEngine.Core.Models.ContractTypes;
using DraftEngine.Core.Services;
using DraftEngine.Data;
using DraftEngine.Documents.Builders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Net.Http;

namespace DraftEngine.App.Services;

/// <summary>
/// Registers all DraftEngine application services in the dependency injection container.
/// </summary>
public static class ServiceRegistration
{
    /// <summary>
    /// Adds the DraftEngine DbContext (SQLite, path from <see cref="AppOptions.Data"/>),
    /// page view models, navigation, the AI drafting service (real OpenAI client when a key
    /// is configured, friendly stand-in otherwise) and document building services.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="options">Application options loaded from appsettings.json + environment.</param>
    public static IServiceCollection AddDraftEngine(this IServiceCollection services, AppOptions options)
    {
        services.AddSingleton(options);

        // SQLite + the DbContext (connection string from appsettings.json; environment
        // variables such as %APPDATA% are expanded inside AddDraftEngineData).
        services.AddDraftEngineData(options.Data.ConnectionString);

        // DbContext-backed application services (contract, clause, field, chat, export).
        services.AddContractServices();
        services.AddSingleton<IContractTypeRegistry>(ContractTypeRegistry.Instance);

        // Clause management (user-owned clauses).
        services.AddTransient<IClauseManagementService, ClauseManagementService>();

        // AI privacy (consent, configurable endpoint, redaction).
        services.AddSingleton<IAiConsentService, AiConsentService>();
        services.AddSingleton<IAiEndpointSettings, AiEndpointSettings>();
        services.AddSingleton<IAiRedactionService, AiRedactionService>();

        // Contract editing, duplicate and archive.
        services.AddTransient<IContractEditService, ContractEditService>();
        services.AddTransient<IExportHistoryService, ExportHistoryService>();

        // Contract analysis: deterministic always; AI review uses consent + redaction.
        services.AddSingleton<DraftEngine.Analysis.IAiReviewer, DraftEngine.App.Services.Analysis.AppAiReviewer>();
        services.AddSingleton<DraftEngine.App.Services.Analysis.IAnalysisService>(provider =>
            new DraftEngine.App.Services.Analysis.AnalysisService(
                provider.GetRequiredService<IDatabaseContextFactory>(),
                provider.GetRequiredService<DraftEngine.App.Services.Settings.IAppSettingsService>(),
                provider.GetRequiredService<DraftEngine.Analysis.IAiReviewer>(),
                provider.GetRequiredService<DraftEngine.Core.Interfaces.IPlanService>()));

        // Portable encrypted backup/restore and plain data export.
        services.AddSingleton<IPortableBackupService>(provider => new PortableBackupService(
            provider.GetRequiredService<IDatabaseContextFactory>(),
            provider.GetRequiredService<DraftEngine.App.Services.Settings.IAppSettingsService>(),
            protector: provider.GetRequiredService<DraftEngine.App.Services.Settings.ISecretProtector>(),
            planService: provider.GetRequiredService<DraftEngine.Core.Interfaces.IPlanService>()));

        // Wizard draft persistence, optional offline license activation and signed update checks.
        services.AddTransient<IWizardDraftService, WizardDraftService>();
        services.AddSingleton<
            DraftEngine.App.Services.Licensing.ILicenseVerifier,
            DraftEngine.App.Services.Licensing.EmbeddedLicenseVerifier>();
        services.AddSingleton<
            DraftEngine.App.Services.Licensing.ILicenseService,
            DraftEngine.App.Services.Licensing.LicenseService>();
        services.AddSingleton<TimeProvider>(TimeProvider.System);
        services.AddSingleton<
            DraftEngine.App.Services.Licensing.IMachineIdProvider,
            DraftEngine.App.Services.Licensing.MachineIdProvider>();
        services.AddSingleton<
            DraftEngine.Core.Interfaces.IPlanService,
            DraftEngine.App.Services.Licensing.PlanService>();
        services.AddSingleton<IUpgradeDialogService, UpgradeDialogService>();
        services.AddSingleton<ILicenseActivationDialogService, LicenseActivationDialogService>();

        // Local privacy controls: export (existing backup service) and delete-all-local-data.
        services.AddSingleton<ILocalDataResetService>(provider => new LocalDataResetService(
            provider.GetRequiredService<IDatabaseContextFactory>(),
            provider.GetRequiredService<DraftEngine.App.Services.Settings.IAppSettingsService>()));
        services.AddSingleton<IDeleteAllDataDialogService, DeleteAllDataDialogService>();
        // Signed update flow: one shared HTTP client, confirmation prompts and a pre-update snapshot.
        services.AddHttpClient("updates", client => client.Timeout = TimeSpan.FromSeconds(30));
        services.AddSingleton<DraftEngine.App.Services.Updates.IUpdatePrompt,
            DraftEngine.App.Services.Updates.WpfUpdatePrompt>();
        services.AddSingleton(provider =>
        {
            var options = provider.GetRequiredService<AppOptions>();
            return new DraftEngine.App.Services.Updates.UpdateSnapshotService(
                options.Data.ConnectionString,
                System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "DraftEngine",
                    "updates"));
        });
        services.AddSingleton<UpdateFlowViewModel>();

        // Localization: resx-backed strings, live language switching and persistence.
        services.AddSingleton<ILanguagePreferenceStore, RegistryLanguagePreferenceStore>();
        services.AddSingleton<ILocalizationService, LocalizationService>();

        // Theme: Light/Dark/Follow-Windows, applied live and persisted.
        services.AddSingleton<ISystemThemeProvider, RegistrySystemThemeProvider>();
        services.AddSingleton<IThemeService, ThemeService>();

        // Local user profile: chooses which existing pages are visible. No account, no network.
        services.AddSingleton<DraftEngine.App.Services.Profiles.IProfileService,
            DraftEngine.App.Services.Profiles.ProfileService>();

        // Page view models (singletons: navigation caches them).
        services.AddSingleton<DashboardViewModel>();
        services.AddSingleton<NewContractViewModel>();
        services.AddSingleton<ContractsListViewModel>();
        services.AddSingleton<ContractDetailViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<ClauseManagerViewModel>();
        services.AddSingleton<ArchivedContractsViewModel>();
        services.AddSingleton<AboutViewModel>();
        services.AddSingleton<AnalyzeViewModel>();
        services.AddSingleton<MainViewModel>();

        // Navigation.
        services.AddSingleton<INavigationService, NavigationService>();

        // New Contract wizard support (dialog helper).
        services.AddContractWizard();

        // AI drafting: the real OpenAI client when a key is configured, otherwise a
        // stand-in that throws the typed "key missing" exception so the UI can guide
        // the user to Settings. Non-AI features keep working either way.
        // The key saved in Settings (encrypted) wins over appsettings/environment, and is
        // re-read on every call so changes apply without a restart.
        services.AddAppSettings();
        services.AddSingleton<IContractAiService, SettingsBackedAiService>();

        // Document building (the composite delegates to the specialized builders).
        services.AddSingleton<IDocxBuilder, DocxBuilder>();
        services.AddSingleton<IPdfBuilder, PdfBuilder>();
        services.AddSingleton<IDocumentBuilder, DocumentBuilder>();

        // Document export recording.
        // Document export recording (UI depends on Core.Interfaces.IDocumentExportService;
        // the EF implementation implements Core.Services.IDocumentExportService).
        services.AddTransient<DraftEngine.Core.Interfaces.IDocumentExportService>(sp =>
            new DocumentExportServiceAdapter(sp.GetRequiredService<DraftEngine.Core.Services.IDocumentExportService>()));

        return services;
    }
}
