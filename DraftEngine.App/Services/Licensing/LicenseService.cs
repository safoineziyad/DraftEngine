using System;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using DraftEngine.App.Configuration;
using DraftEngine.App.Services.Settings;
using DraftEngine.Core.Interfaces;
using DraftEngine.Core.Licensing;
using DraftEngine.Core.Models;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace DraftEngine.App.Services.Licensing;

/// <summary>
/// Offline license service. Activation keys are verified with the embedded public key and
/// stored encrypted with DPAPI under <c>%APPDATA%\DraftEngine\license.dat</c>. When the
/// feature is off, <see cref="LoadAsync"/> returns <see cref="LicenseStatus.Disabled"/>
/// without touching the file system.
/// </summary>
public sealed class LicenseService : ILicenseService
{
    private readonly AppOptions _options;
    private readonly ISecretProtector _protector;
    private readonly ILicenseVerifier _verifier;
    private readonly IDatabaseContextFactory _databaseFactory;
    private readonly TimeProvider _timeProvider;
    private readonly IMachineIdProvider _machineIdProvider;
    private readonly string _licensePath;

    private static string L(string key, string fallback)
    {
        var value = DraftEngine.App.Services.Localization.LocalizationSource.Current.Service?.GetString(key);
        return string.IsNullOrEmpty(value) || value == key || value == $"[{key}]" ? fallback : value;
    }

    private LicenseEvaluation _current =
        new(LicenseStatus.Missing, null, L("License.Status.NotActivated", "No license has been activated."));

    /// <inheritdoc />
    public bool IsEnabled => _options.Features.LicensingEnabled;

    /// <inheritdoc />
    public LicenseEvaluation Current => _current;

    /// <summary>Creates the service and resolves the local activation file path.</summary>
    public LicenseService(
        AppOptions options,
        ISecretProtector protector,
        ILicenseVerifier verifier,
        IDatabaseContextFactory databaseFactory,
        TimeProvider? timeProvider = null,
        IMachineIdProvider? machineIdProvider = null,
        string? licensePath = null)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _protector = protector ?? throw new ArgumentNullException(nameof(protector));
        _verifier = verifier ?? throw new ArgumentNullException(nameof(verifier));
        _databaseFactory = databaseFactory ?? throw new ArgumentNullException(nameof(databaseFactory));
        _timeProvider = timeProvider ?? TimeProvider.System;
        _machineIdProvider = machineIdProvider ?? new MachineIdProvider();
        _licensePath = licensePath ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "DraftEngine",
                "license.dat");
    }

    /// <inheritdoc />
    public async Task<LicenseEvaluation> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (!IsEnabled)
        {
            return _current = LicenseEvaluation.Disabled;
        }

        if (!File.Exists(_licensePath))
        {
            return _current = new LicenseEvaluation(
                LicenseStatus.Missing,
                null,
                L("License.Status.NotActivatedOnComputer", "No license has been activated on this computer."));
        }

        StoredLicense? stored;
        try
        {
            var protectedText = await File.ReadAllTextAsync(_licensePath, cancellationToken);
            var plaintext = _protector.Unprotect(protectedText);
            if (string.IsNullOrWhiteSpace(plaintext))
            {
                return _current = new LicenseEvaluation(
                    LicenseStatus.InvalidPayload,
                    null,
                    L("License.Status.ReadFailed", "The saved license could not be read. Enter your license key again."));
            }

            stored = JsonSerializer.Deserialize<StoredLicense>(plaintext);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Could not read the saved license activation.");
            return _current = new LicenseEvaluation(
                LicenseStatus.InvalidPayload,
                null,
                "The saved license could not be read. Enter your license key again.");
        }

        if (stored is null || string.IsNullOrWhiteSpace(stored.LicenseKey))
        {
            return _current = new LicenseEvaluation(
                LicenseStatus.Missing,
                null,
                L("License.Status.NotActivatedOnComputer", "No license has been activated on this computer."));
        }

        var machineId = _machineIdProvider.CurrentMachineId;
        if (!string.IsNullOrWhiteSpace(stored.MachineId) &&
            !string.Equals(stored.MachineId, machineId, StringComparison.Ordinal))
        {
            return _current = new LicenseEvaluation(
                LicenseStatus.MachineMismatch,
                null,
                "This saved license activation belongs to a different computer.");
        }

        var now = _timeProvider.GetUtcNow();
        var grace = TimeSpan.FromDays(Math.Max(0, _options.Features.LicenseGracePeriodDays));
        var evaluation = _verifier.Verify(
            stored.LicenseKey,
            now,
            grace,
            stored.LastVerifiedUtc,
            machineId);

        if (evaluation.IsUsable)
        {
            // Keep the rollback guard useful across restarts, then mirror the signed tier
            // into the existing local user row (no new subscription model).
            stored.LastVerifiedUtc = now;
            stored.MachineId = machineId;
            await TryPersistAsync(stored);
        }

        if (evaluation.License is not null)
        {
            await SyncSubscriptionAsync(evaluation, cancellationToken);
        }

        return _current = evaluation;
    }

    /// <inheritdoc />
    public async Task<LicenseEvaluation> ActivateAsync(
        string licenseKey,
        CancellationToken cancellationToken = default)
    {
        if (!IsEnabled)
        {
            return _current = LicenseEvaluation.Disabled;
        }

        if (string.IsNullOrWhiteSpace(licenseKey))
        {
            return _current = new LicenseEvaluation(
                LicenseStatus.Missing,
                null,
                L("License.Status.PasteKey", "Paste the license key you received."));
        }

        var grace = TimeSpan.FromDays(Math.Max(0, _options.Features.LicenseGracePeriodDays));
        var now = _timeProvider.GetUtcNow();
        var machineId = _machineIdProvider.CurrentMachineId;
        var evaluation = _verifier.Verify(licenseKey.Trim(), now, grace, machineId: machineId);
        if (!evaluation.IsUsable)
        {
            return _current = evaluation;
        }

        var stored = new StoredLicense
        {
            LicenseKey = licenseKey.Trim(),
            LastVerifiedUtc = now,
            MachineId = machineId,
        };

        await PersistAsync(stored, cancellationToken);
        await SyncSubscriptionAsync(evaluation, cancellationToken);
        return _current = evaluation;
    }

    private async Task PersistAsync(StoredLicense stored, CancellationToken cancellationToken)
    {
        var json = JsonSerializer.Serialize(stored);
        var protectedText = _protector.Protect(json);
        var directory = Path.GetDirectoryName(_licensePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await File.WriteAllTextAsync(_licensePath, protectedText, cancellationToken);
    }

    private async Task TryPersistAsync(StoredLicense stored)
    {
        try
        {
            await PersistAsync(stored, CancellationToken.None);
        }
        catch (Exception ex)
        {
            // A valid license must not be rejected just because the last-check timestamp
            // could not be updated. Activation itself uses PersistAsync and does surface errors.
            Log.Warning(ex, "Could not update the saved license state.");
        }
    }

    private async Task SyncSubscriptionAsync(
        LicenseEvaluation evaluation,
        CancellationToken cancellationToken)
    {
        try
        {
            using var context = _databaseFactory.CreateContext();
            var user = await context.Set<User>()
                .SingleOrDefaultAsync(candidate => candidate.Id == 1, cancellationToken);
            if (user is null)
            {
                return;
            }

            user.SubscriptionTier = evaluation.IsUsable ? evaluation.Tier : "Free";
            user.SubscriptionExpiresAt = evaluation.ExpiresAt?.UtcDateTime;
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            // The signed license remains authoritative; a read-only database must not make
            // an otherwise valid license unusable.
            Log.Warning(ex, "Could not mirror the license into the local user record.");
        }
    }

    /// <summary>On-disk shape; the whole JSON blob is DPAPI-protected before writing.</summary>
    private sealed class StoredLicense
    {
        public string LicenseKey { get; set; } = string.Empty;
        public DateTimeOffset? LastVerifiedUtc { get; set; }
        public string? MachineId { get; set; }
    }
}
