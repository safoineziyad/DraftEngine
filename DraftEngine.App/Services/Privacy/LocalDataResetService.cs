using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DraftEngine.Core.Interfaces;
using DraftEngine.Core.Models;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace DraftEngine.App.Services.Privacy;

/// <summary>
/// Result of a local data reset: how many rows were deleted and how many files were
/// removed or could not be removed.
/// </summary>
public sealed record LocalDataResetResult(
    int ContractsRemoved,
    int CustomClausesRemoved,
    int WizardDraftsRemoved,
    int FilesRemoved,
    int FilesNotRemoved);

/// <summary>
/// Deletes all user-owned local data: contract rows, user-owned clauses, drafts and wizard
/// drafts, resets the single local user row, and removes local settings, license, logs,
/// app-owned backups and pre-update snapshots. App binaries and backups saved outside the
/// app data folder are never touched.
/// </summary>
public interface ILocalDataResetService
{
    /// <summary>Deletes all local user data and returns what was removed.</summary>
    Task<LocalDataResetResult> ResetAsync(CancellationToken cancellationToken = default);
}

/// <summary>Resolves the local data and update snapshot folders.</summary>
public static class LocalDataResetPaths
{
    /// <summary>
    /// Returns the folder that holds the local data files: the DRAFTENGINE_DATA_DIR override
    /// when set, otherwise %APPDATA%\DraftEngine.
    /// </summary>
    public static string ResolveDataDirectory()
    {
        var overrideDir = Environment.GetEnvironmentVariable("DRAFTENGINE_DATA_DIR");
        if (!string.IsNullOrWhiteSpace(overrideDir))
        {
            return overrideDir.Trim();
        }

        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "DraftEngine");
    }

    /// <summary>
    /// Returns the folder that holds pre-update database snapshots: %LOCALAPPDATA%\DraftEngine\updates,
    /// or the "updates" folder under DRAFTENGINE_DATA_DIR when that override is set.
    /// </summary>
    public static string ResolveUpdatesDirectory()
    {
        var overrideDir = Environment.GetEnvironmentVariable("DRAFTENGINE_DATA_DIR");
        if (!string.IsNullOrWhiteSpace(overrideDir))
        {
            return Path.Combine(overrideDir.Trim(), "updates");
        }

        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DraftEngine",
            "updates");
    }

    /// <summary>True when the file name is a pre-update database snapshot.</summary>
    public static bool IsPreUpdateSnapshot(string fileName) =>
        fileName.StartsWith("pre-update-", StringComparison.OrdinalIgnoreCase) &&
        fileName.EndsWith(".db", StringComparison.OrdinalIgnoreCase);

    /// <summary>True when the file name is a database migration snapshot.</summary>
    public static bool IsDatabaseSnapshot(string fileName) =>
        fileName.StartsWith("draftengine.db.backup-", StringComparison.OrdinalIgnoreCase);
}

/// <inheritdoc />
public sealed class LocalDataResetService : ILocalDataResetService
{
    private readonly IDatabaseContextFactory _contextFactory;
    private readonly DraftEngine.App.Services.Settings.IAppSettingsService? _settingsService;
    private readonly string? _dataDirectory;
    private readonly string? _updatesDirectory;

    /// <summary>Creates the reset service.</summary>
    public LocalDataResetService(
        IDatabaseContextFactory contextFactory,
        DraftEngine.App.Services.Settings.IAppSettingsService? settingsService = null,
        string? dataDirectory = null,
        string? updatesDirectory = null)
    {
        _contextFactory = contextFactory ?? throw new ArgumentNullException(nameof(contextFactory));
        _settingsService = settingsService;
        _dataDirectory = dataDirectory;
        _updatesDirectory = updatesDirectory;
    }

    /// <inheritdoc />
    public async Task<LocalDataResetResult> ResetAsync(CancellationToken cancellationToken = default)
    {
        int contractsRemoved;
        int customClausesRemoved;
        int wizardDraftsRemoved;

        await using (var context = _contextFactory.CreateContext())
        {
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

            // Children first, then parents, so foreign keys are never violated.
            await context.Set<ContractAnalysis>().ExecuteDeleteAsync(cancellationToken);
            await context.Set<ContractClause>().ExecuteDeleteAsync(cancellationToken);
            await context.Set<ContractField>().ExecuteDeleteAsync(cancellationToken);
            await context.Set<ChatMessage>().ExecuteDeleteAsync(cancellationToken);
            await context.Set<ContractVersion>().ExecuteDeleteAsync(cancellationToken);
            await context.Set<GeneratedDocument>().ExecuteDeleteAsync(cancellationToken);
            contractsRemoved = await context.Set<Contract>().ExecuteDeleteAsync(cancellationToken);

            // System clauses stay (they are product content, not user data). User-owned
            // clauses are deleted.
            customClausesRemoved = await context.Set<Clause>()
                .Where(clause => !clause.IsSystem)
                .ExecuteDeleteAsync(cancellationToken);
            wizardDraftsRemoved = await context.Set<WizardDraft>().ExecuteDeleteAsync(cancellationToken);

            // Keep the single seeded local user row (id = 1) so the single-user foreign key
            // stays valid, but clear the secret column and any commercial state on it.
            await context.Set<User>()
                .Where(user => user.Id == 1)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(user => user.OpenAiApiKeyEncrypted, string.Empty)
                    .SetProperty(user => user.SubscriptionTier, "Free")
                    .SetProperty(user => user.SubscriptionExpiresAt, (DateTime?)null),
                    cancellationToken);

            await transaction.CommitAsync(cancellationToken);
        }

        var dataDirectory = _dataDirectory ?? LocalDataResetPaths.ResolveDataDirectory();
        var updatesDirectory = _updatesDirectory ?? LocalDataResetPaths.ResolveUpdatesDirectory();
        var (filesRemoved, filesNotRemoved) = DeleteLocalFiles(dataDirectory, updatesDirectory);

        // Drop the decrypted API key from memory as well; the next settings read sees defaults.
        if (_settingsService is not null)
        {
            try
            {
                await _settingsService.ReloadAsync();
            }
            catch (Exception ex)
            {
                Log.Warning("Settings reload after local reset failed ({ExceptionType}).", ex.GetType().Name);
            }
        }

        return new LocalDataResetResult(
            contractsRemoved,
            customClausesRemoved,
            wizardDraftsRemoved,
            filesRemoved,
            filesNotRemoved);
    }

    private static (int Removed, int NotRemoved) DeleteLocalFiles(string dataDirectory, string updatesDirectory)
    {
        var removed = 0;
        var notRemoved = 0;

        void RemoveFile(string path)
        {
            try
            {
                if (!File.Exists(path))
                {
                    return;
                }

                File.Delete(path);
                removed++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                notRemoved++;
                Log.Warning("Could not remove a local data file ({ExceptionType}).", ex.GetType().Name);
            }
        }

        // Settings, license and database migration snapshots live directly in the data folder.
        RemoveFile(Path.Combine(dataDirectory, "settings.json"));
        RemoveFile(Path.Combine(dataDirectory, "license.dat"));
        foreach (var file in EnumerateFilesSafe(dataDirectory))
        {
            if (LocalDataResetPaths.IsDatabaseSnapshot(Path.GetFileName(file)))
            {
                RemoveFile(file);
            }
        }

        // Log files: remove the files, keep the folder.
        foreach (var file in EnumerateFilesSafe(Path.Combine(dataDirectory, "logs")))
        {
            RemoveFile(file);
        }

        // App-owned pre-import restore points. Backups the user saved to another folder are
        // outside this directory and are not touched.
        foreach (var file in EnumerateFilesSafe(Path.Combine(dataDirectory, "backups")))
        {
            RemoveFile(file);
        }

        // Pre-update database snapshots: only the pre-update-*.db files, nothing else in the
        // updates folder.
        foreach (var directory in new[] { updatesDirectory, Path.Combine(dataDirectory, "updates") }
                     .Where(path => !string.IsNullOrWhiteSpace(path))
                     .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            foreach (var file in EnumerateFilesSafe(directory))
            {
                if (LocalDataResetPaths.IsPreUpdateSnapshot(Path.GetFileName(file)))
                {
                    RemoveFile(file);
                }
            }
        }

        return (removed, notRemoved);
    }

    private static IEnumerable<string> EnumerateFilesSafe(string directory)
    {
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
        {
            return Array.Empty<string>();
        }

        try
        {
            return Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories).ToArray();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warning("Could not list a local data folder ({ExceptionType}).", ex.GetType().Name);
            return Array.Empty<string>();
        }
    }
}
