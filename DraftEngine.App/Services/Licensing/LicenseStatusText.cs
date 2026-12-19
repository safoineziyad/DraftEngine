using System;
using DraftEngine.App.Services.Localization;
using DraftEngine.Core.Licensing;

namespace DraftEngine.App.Services.Licensing;

public static class LicenseStatusFormatter
{
    public static string Format(ILocalizationService localization, LicenseEvaluation evaluation)
    {
        var key = evaluation.Status switch
        {
            LicenseStatus.Disabled => "License.Status.Disabled",
            LicenseStatus.Missing => "License.Status.Missing",
            LicenseStatus.Malformed => "License.Status.Malformed",
            LicenseStatus.InvalidSignature => "License.Status.InvalidSignature",
            LicenseStatus.InvalidPayload => "License.Status.InvalidPayload",
            LicenseStatus.NotYetValid => "License.Status.NotYetValid",
            LicenseStatus.Expired => "License.Status.Expired",
            LicenseStatus.InGrace => "License.Status.Grace",
            LicenseStatus.Revoked => "License.Status.Revoked",
            LicenseStatus.MachineMismatch => "License.Status.MachineMismatch",
            LicenseStatus.ClockRollback => "License.Status.ClockRollback",
            LicenseStatus.Valid when evaluation.ExpiresAt is not null => "License.Status.ValidUntil",
            _ => "License.Status.Valid"
        };

        return key == "License.Status.ValidUntil"
            ? localization.GetString(key, evaluation.ExpiresAt!.Value.ToLocalTime().ToString("d", localization.Culture))
            : localization.GetString(key);
    }
}
