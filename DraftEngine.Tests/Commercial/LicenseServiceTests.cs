using DraftEngine.App.Configuration;
using DraftEngine.App.Services.Licensing;
using DraftEngine.App.Services.Settings;
using DraftEngine.Core.Licensing;
using DraftEngine.Data;
using DraftEngine.Tests.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace DraftEngine.Tests.Commercial;

/// <summary>
/// Tests for <see cref="LicenseService" />: when <c>Features:LicensingEnabled</c> is off the
/// service reports itself as disabled and does not touch the license file.
/// </summary>
public class LicenseServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DraftEngineDbContext _dbContext;
    private readonly TestDatabaseContextFactory _factory;
    private readonly LicenseService _service;

    public LicenseServiceTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<DraftEngineDbContext>()
            .UseSqlite(_connection)
            .Options;

        _dbContext = new DraftEngineDbContext(options);
        _dbContext.Database.EnsureCreated();
        _factory = new TestDatabaseContextFactory(options);

        var appOptions = new AppOptions { Features = { LicensingEnabled = false } };
        _service = new LicenseService(
            appOptions,
            new FakeSecretProtector(),
            new FakeLicenseVerifier(),
            _factory);
    }

    public void Dispose()
    {
        _dbContext.Dispose();
        _connection.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task LoadAsync_LicensingDisabled_ReturnsDisabled()
    {
        Assert.False(_service.IsEnabled);

        var evaluation = await _service.LoadAsync();
        Assert.Equal(LicenseStatus.Disabled, evaluation.Status);
        Assert.False(evaluation.IsUsable);
    }

    [Fact]
    public async Task LoadAsync_EnabledWithoutKey_StartsAsFreeWithoutNetwork()
    {
        using var enabled = new EnabledLicenseFixture(LicenseStatus.Valid, tier: "Pro");

        var evaluation = await enabled.Service.LoadAsync();

        Assert.True(enabled.Service.IsEnabled);
        Assert.Equal(LicenseStatus.Missing, evaluation.Status);
        Assert.False(evaluation.IsUsable);
        Assert.Equal(0, enabled.VerifierCalls);
        var plan = new PlanService(enabled.Service);
        Assert.Equal(PlanState.Free, plan.State);
        Assert.True(plan.CanUse(PlanFeature.ContractType, PlanMatrix.FreeContractType));
        Assert.False(plan.CanUse(PlanFeature.BackupRestore));
    }

    [Fact]
    public async Task ActivateAsync_EnabledWithValidKey_UnlocksProFeatures()
    {
        using var enabled = new EnabledLicenseFixture(LicenseStatus.Valid, tier: "Pro");

        var evaluation = await enabled.Service.ActivateAsync("DE1.test.test");

        Assert.Equal(LicenseStatus.Valid, evaluation.Status);
        Assert.True(evaluation.IsUsable);
        var plan = new PlanService(enabled.Service);
        Assert.Equal(PlanState.Pro, plan.State);
        Assert.True(plan.CanUse(PlanFeature.ContractType, "ConsultingAgreement"));
        Assert.True(plan.CanUse(PlanFeature.CleanDocumentExport));
    }

    [Fact]
    public async Task ActivateAsync_EnabledWithGraceKey_KeepsPaidFeaturesDuringGrace()
    {
        using var enabled = new EnabledLicenseFixture(LicenseStatus.InGrace, tier: "Pro");

        var evaluation = await enabled.Service.ActivateAsync("DE1.test.test");

        Assert.Equal(LicenseStatus.InGrace, evaluation.Status);
        Assert.True(evaluation.IsUsable);
        var plan = new PlanService(enabled.Service);
        Assert.Equal(PlanState.Grace, plan.State);
        Assert.True(plan.CanUse(PlanFeature.BackupRestore));
    }

    private sealed class EnabledLicenseFixture : IDisposable
    {
        private readonly string _licensePath =
            Path.Combine(Path.GetTempPath(), $"de-license-{Guid.NewGuid():N}.dat");

        public EnabledLicenseFixture(LicenseStatus status, string tier)
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            connection.Open();
            var dbOptions = new DbContextOptionsBuilder<DraftEngineDbContext>()
                .UseSqlite(connection)
                .Options;
            var context = new DraftEngineDbContext(dbOptions);
            context.Database.EnsureCreated();
            var factory = new TestDatabaseContextFactory(dbOptions);

            Verifier = new CountingLicenseVerifier(status, tier);
            var appOptions = new AppOptions { Features = { LicensingEnabled = true } };
            Service = new LicenseService(
                appOptions,
                new FakeSecretProtector(),
                Verifier,
                factory,
                licensePath: _licensePath);
            _connection = connection;
            _context = context;
        }

        private readonly SqliteConnection _connection;
        private readonly DraftEngineDbContext _context;
        public CountingLicenseVerifier Verifier { get; }
        public LicenseService Service { get; }
        public int VerifierCalls => Verifier.Calls;

        public void Dispose()
        {
            _context.Dispose();
            _connection.Dispose();
            if (File.Exists(_licensePath))
            {
                File.Delete(_licensePath);
            }
            GC.SuppressFinalize(this);
        }
    }

    private sealed class CountingLicenseVerifier(LicenseStatus status, string tier)
        : DraftEngine.App.Services.Licensing.ILicenseVerifier
    {
        public int Calls { get; private set; }

        public LicenseEvaluation Verify(
            string? licenseKey,
            DateTimeOffset now,
            TimeSpan? gracePeriod = null,
            DateTimeOffset? lastVerifiedUtc = null,
            string? machineId = null)
        {
            Calls++;
            return new LicenseEvaluation(
                status,
                new LicensePayload { Tier = tier },
                "verified");
        }
    }

    private sealed class FakeSecretProtector : ISecretProtector
    {
        public string Protect(string plaintext) => "protected:" + plaintext;
        public string? Unprotect(string protectedValue) => null;
    }

    private sealed class FakeLicenseVerifier : DraftEngine.App.Services.Licensing.ILicenseVerifier
    {
        public DraftEngine.Core.Licensing.LicenseEvaluation Verify(
            string? licenseKey,
            DateTimeOffset now,
            TimeSpan? gracePeriod = null,
            DateTimeOffset? lastVerifiedUtc = null,
            string? machineId = null) =>
            new DraftEngine.Core.Licensing.LicenseEvaluation(
                DraftEngine.Core.Licensing.LicenseStatus.Valid,
                null,
                "valid");
    }
}
