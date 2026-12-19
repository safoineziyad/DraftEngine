using System;

namespace DraftEngine.Core.Licensing;

/// <summary>Single source of truth for Free, Pro, Max, and grace-period entitlements.</summary>
public static class PlanMatrix
{
    public const string FreeContractType = "MutualNda";

    public static bool Allows(PlanState state, PlanFeature feature, string? scope = null)
    {
        var paid = state is PlanState.Pro or PlanState.Max or PlanState.Grace;
        return feature switch
        {
            PlanFeature.ContractType =>
                paid || string.Equals(scope, FreeContractType, StringComparison.OrdinalIgnoreCase),
            PlanFeature.GenerateContract or PlanFeature.ClauseManagerRead => true,
            PlanFeature.Analyze =>
                paid || string.Equals(scope, FreeContractType, StringComparison.OrdinalIgnoreCase),
            PlanFeature.AiPolish or
            PlanFeature.AiAssistant or
            PlanFeature.AnalyzeWithAi or
            PlanFeature.ExportAnalysisReport or
            PlanFeature.ClauseManagerWrite or
            PlanFeature.BackupRestore or
            PlanFeature.DataExport or
            PlanFeature.VersionRestore or
            PlanFeature.DuplicateContract or
            PlanFeature.CleanDocumentExport => paid,
            _ => false
        };
    }
}
