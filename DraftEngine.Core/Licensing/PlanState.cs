namespace DraftEngine.Core.Licensing;

/// <summary>The effective entitlement state used to evaluate application features.</summary>
public enum PlanState
{
    Free,
    Pro,
    Max,
    Expired,
    Revoked,
    Grace
}
