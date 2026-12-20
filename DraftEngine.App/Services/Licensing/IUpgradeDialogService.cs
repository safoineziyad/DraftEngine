using DraftEngine.Core.Licensing;

namespace DraftEngine.App.Services.Licensing;

public interface IUpgradeDialogService
{
    void Show(PlanFeature feature, PlanState state);
}
