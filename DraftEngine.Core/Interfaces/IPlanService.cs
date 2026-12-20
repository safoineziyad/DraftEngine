using DraftEngine.Core.Licensing;

namespace DraftEngine.Core.Interfaces;

/// <summary>Provides the effective plan state and enforces feature entitlements.</summary>
public interface IPlanService
{
    PlanState State { get; }

    bool CanUse(PlanFeature feature, string? scope = null);

    void Demand(PlanFeature feature, string? scope = null);
}
