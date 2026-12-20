namespace DraftEngine.Core.Licensing;

/// <summary>Features evaluated by the central plan matrix.</summary>
public enum PlanFeature
{
    ContractType,
    GenerateContract,
    AiPolish,
    AiAssistant,
    Analyze,
    AnalyzeWithAi,
    ExportAnalysisReport,
    ClauseManagerRead,
    ClauseManagerWrite,
    BackupRestore,
    DataExport,
    VersionRestore,
    DuplicateContract,
    CleanDocumentExport
}
