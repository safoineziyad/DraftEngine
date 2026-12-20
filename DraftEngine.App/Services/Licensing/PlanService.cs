using System;
using DraftEngine.Core.Interfaces;
using DraftEngine.Core.Licensing;

namespace DraftEngine.App.Services.Licensing;

/// <summary>Maps the verified license evaluation to the central feature matrix.</summary>
public sealed class PlanService : IPlanService
{
    private readonly ILicenseService _licenseService;

    public PlanService(ILicenseService licenseService) =>
        _licenseService = licenseService ?? throw new ArgumentNullException(nameof(licenseService));

    public PlanState State
    {
        get
        {
            var evaluation = _licenseService.Current;
            return evaluation.Status switch
            {
                LicenseStatus.Revoked => PlanState.Revoked,
                LicenseStatus.Expired => PlanState.Expired,
                LicenseStatus.InGrace => PlanState.Grace,
                LicenseStatus.Valid => ParseTier(evaluation.Tier),
                _ => PlanState.Free
            };
        }
    }

    public bool CanUse(PlanFeature feature, string? scope = null)
    {
        // Licensing disabled keeps the pre-licensing behaviour: no feature gating.
        if (!_licenseService.IsEnabled)
        {
            return true;
        }
        return PlanMatrix.Allows(State, feature, scope);
    }

    public void Demand(PlanFeature feature, string? scope = null)
    {
        if (!_licenseService.IsEnabled)
        {
            return;
        }
        var state = State;
        if (!PlanMatrix.Allows(state, feature, scope))
        {
            throw new PlanAccessDeniedException(feature, state);
        }
    }

    private static PlanState ParseTier(string? tier) => tier?.Trim().ToUpperInvariant() switch
    {
        "PRO" => PlanState.Pro,
        "MAX" => PlanState.Max,
        _ => PlanState.Free
    };
}
