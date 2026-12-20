using System;

namespace DraftEngine.Core.Licensing;

/// <summary>Raised when an operation is not included in the effective plan.</summary>
public sealed class PlanAccessDeniedException : InvalidOperationException
{
    public PlanFeature Feature { get; }
    public PlanState State { get; }

    public PlanAccessDeniedException(PlanFeature feature, PlanState state)
        : base($"The {feature} feature is not available on the {state} plan.")
    {
        Feature = feature;
        State = state;
    }
}
