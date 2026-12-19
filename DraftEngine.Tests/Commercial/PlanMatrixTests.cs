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

    private sealed class FakeLicenseService(LicenseEvaluation current)
        : DraftEngine.App.Services.Licensing.ILicenseService
    {
        public bool IsEnabled => true;
        public LicenseEvaluation Current { get; } = current;
        public Task<LicenseEvaluation> LoadAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Current);
        public Task<LicenseEvaluation> ActivateAsync(string licenseKey, CancellationToken cancellationToken = default) =>
            Task.FromResult(Current);
    }
}
