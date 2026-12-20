using DraftEngine.App.Services.Licensing;
using DraftEngine.Core.Licensing;

namespace DraftEngine.Tests.Commercial;

public sealed class PlanMatrixTests
{
    [Theory]
    [InlineData(PlanState.Free)]
    [InlineData(PlanState.Expired)]
    [InlineData(PlanState.Revoked)]
    public void RestrictedStates_KeepFreeFeaturesAndDenyPaidFeatures(PlanState state)
    {
        Assert.True(PlanMatrix.Allows(state, PlanFeature.GenerateContract));
        Assert.True(PlanMatrix.Allows(state, PlanFeature.ClauseManagerRead));
        Assert.True(PlanMatrix.Allows(state, PlanFeature.ContractType, PlanMatrix.FreeContractType));
        Assert.False(PlanMatrix.Allows(state, PlanFeature.ContractType, "ConsultingAgreement"));
        Assert.False(PlanMatrix.Allows(state, PlanFeature.BackupRestore));
        Assert.False(PlanMatrix.Allows(state, PlanFeature.AiAssistant));
    }

    [Theory]
    [InlineData(PlanState.Pro)]
    [InlineData(PlanState.Max)]
    [InlineData(PlanState.Grace)]
    public void PaidAndGraceStates_AllowAdvancedFeatures(PlanState state)
    {
        Assert.True(PlanMatrix.Allows(state, PlanFeature.ContractType, "ConsultingAgreement"));
        Assert.True(PlanMatrix.Allows(state, PlanFeature.AiPolish));
        Assert.True(PlanMatrix.Allows(state, PlanFeature.BackupRestore));
        Assert.True(PlanMatrix.Allows(state, PlanFeature.CleanDocumentExport));
    }

    [Theory]
    [InlineData(LicenseStatus.Disabled, PlanState.Free)]
    [InlineData(LicenseStatus.Missing, PlanState.Free)]
    [InlineData(LicenseStatus.InvalidSignature, PlanState.Free)]
    [InlineData(LicenseStatus.Expired, PlanState.Expired)]
    [InlineData(LicenseStatus.Revoked, PlanState.Revoked)]
    [InlineData(LicenseStatus.InGrace, PlanState.Grace)]
    public void PlanService_MapsLicenseStatuses(LicenseStatus status, PlanState expected)
    {
        var service = new PlanService(new FakeLicenseService(
            new LicenseEvaluation(status, status is LicenseStatus.InGrace or LicenseStatus.Expired
                ? new LicensePayload { Tier = "Pro" }
                : null, "test")));

        Assert.Equal(expected, service.State);
    }

    [Theory]
    [InlineData("Pro", PlanState.Pro)]
    [InlineData("Max", PlanState.Max)]
    [InlineData("unknown", PlanState.Free)]
    public void PlanService_MapsValidTiers(string tier, PlanState expected)
    {
        var service = new PlanService(new FakeLicenseService(
            new LicenseEvaluation(LicenseStatus.Valid, new LicensePayload { Tier = tier }, "valid")));

        Assert.Equal(expected, service.State);
    }

    [Fact]
    public void PlanService_WhenLicensingDisabled_AllowsAllFeatures()
    {
        var service = new PlanService(new FakeLicenseService(
            LicenseEvaluation.Disabled, enabled: false));

        Assert.True(service.CanUse(PlanFeature.ContractType, "ConsultingAgreement"));
        Assert.True(service.CanUse(PlanFeature.CleanDocumentExport));
        Assert.True(service.CanUse(PlanFeature.BackupRestore));
        var exception = Record.Exception(() => service.Demand(PlanFeature.AiAssistant));
        Assert.Null(exception);
    }

    [Fact]
    public void PlanService_WhenEnabledAndMissingKey_BehavesAsFreePlan()
    {
        var service = new PlanService(new FakeLicenseService(
            new LicenseEvaluation(LicenseStatus.Missing, null, "missing")));

        Assert.Equal(PlanState.Free, service.State);
        Assert.True(service.CanUse(PlanFeature.ContractType, PlanMatrix.FreeContractType));
        Assert.True(service.CanUse(PlanFeature.GenerateContract));
        Assert.False(service.CanUse(PlanFeature.ContractType, "ConsultingAgreement"));
        Assert.False(service.CanUse(PlanFeature.BackupRestore));
        Assert.Throws<PlanAccessDeniedException>(() => service.Demand(PlanFeature.AiAssistant));
    }

    [Fact]
    public void PlanService_ValidPaidKey_AllowsPaidFeatures()
    {
        var service = new PlanService(new FakeLicenseService(
            new LicenseEvaluation(LicenseStatus.Valid, new LicensePayload { Tier = "Pro" }, "valid")));

        Assert.Equal(PlanState.Pro, service.State);
        Assert.True(service.CanUse(PlanFeature.ContractType, "ConsultingAgreement"));
        Assert.True(service.CanUse(PlanFeature.CleanDocumentExport));
        Assert.True(service.CanUse(PlanFeature.AiAssistant));
    }

    [Fact]
    public void PlanService_GracePeriod_AllowsPaidFeatures()
    {
        var service = new PlanService(new FakeLicenseService(
            new LicenseEvaluation(LicenseStatus.InGrace, new LicensePayload { Tier = "Pro" }, "grace")));

        Assert.Equal(PlanState.Grace, service.State);
        Assert.True(service.CanUse(PlanFeature.ContractType, "ConsultingAgreement"));
        Assert.True(service.CanUse(PlanFeature.BackupRestore));
    }

    private sealed class FakeLicenseService(LicenseEvaluation current, bool enabled = true)
        : DraftEngine.App.Services.Licensing.ILicenseService
    {
        public bool IsEnabled => enabled;
        public LicenseEvaluation Current { get; } = current;
        public Task<LicenseEvaluation> LoadAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Current);
        public Task<LicenseEvaluation> ActivateAsync(string licenseKey, CancellationToken cancellationToken = default) =>
            Task.FromResult(Current);
    }
}
