using System;
using System.Windows;
using DraftEngine.App.Services.Localization;
using DraftEngine.Core.Licensing;

namespace DraftEngine.App.Services.Licensing;

public sealed class UpgradeDialogService : IUpgradeDialogService
{
    private readonly ILocalizationService _localization;

    public UpgradeDialogService(ILocalizationService localization) =>
        _localization = localization ?? throw new ArgumentNullException(nameof(localization));

    public void Show(PlanFeature feature, PlanState state)
    {
        var featureKey = $"Plan.Feature.{feature}";
        var stateKey = $"Plan.State.{state}";
        var featureName = LocalizedOrFallback(featureKey, feature.ToString());
        var stateName = LocalizedOrFallback(stateKey, state.ToString());
        var title = LocalizedOrFallback("Plan.Upgrade.Title", "Upgrade plan");
        var message = _localization.GetString("Plan.Upgrade.Body", featureName, stateName);
        MessageBox.Show(
            Application.Current?.MainWindow,
            message,
            title,
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private string LocalizedOrFallback(string key, string fallback)
    {
        var value = _localization.GetString(key);
        return string.Equals(value, key, StringComparison.Ordinal) ? fallback : value;
    }
}
