using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using DraftEngine.App.Configuration;
using DraftEngine.App.Services;
using DraftEngine.App.Services.Privacy;
using DraftEngine.Core.Enums;
using DraftEngine.Core.Models;
using DraftEngine.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DraftEngine.App.Tests;

/// <summary>
/// "Delete all local data": removes all user rows, keeps the seeded local user row with its
/// secrets cleared, keeps system clauses, removes local files and leaves external backups.
/// </summary>
public sealed class LocalDataResetServiceTests : IClassFixture<StartupFixture>
{
    private readonly StartupFixture _fixture;

    public LocalDataResetServiceTests(StartupFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Reset_ClearsUserRows_KeepsLocalUserAndSystemClauses_AndRemovesLocalFilesOnly()
    {
        var root = Path.Combine(Path.GetTempPath(), "draftengine-reset-tests", Guid.NewGuid().ToString("N"));
        var dataDirectory = Path.Combine(root, "data");
        var updatesDirectory = Path.Combine(root, "localappdata", "updates");
        var externalDirectory = Path.Combine(root, "external");
        Directory.CreateDirectory(Path.Combine(dataDirectory, "logs"));
        Directory.CreateDirectory(Path.Combine(dataDirectory, "backups"));
        Directory.CreateDirectory(updatesDirectory);
        Directory.CreateDirectory(externalDirectory);

        // Local data files that must be removed.
        var settingsFile = Touch(Path.Combine(dataDirectory, "settings.json"), "{}");
        var licenseFile = Touch(Path.Combine(dataDirectory, "license.dat"), "license");
        var logFile = Touch(Path.Combine(dataDirectory, "logs", "app-20261222.log"), "log");
        var appBackup = Touch(Path.Combine(dataDirectory, "backups", "pre-import-old.debk"), "backup");
        var dbSnapshot = Touch(Path.Combine(dataDirectory, "draftengine.db.backup-20260101"), "snapshot");
        var preUpdate = Touch(Path.Combine(updatesDirectory, "pre-update-1.db"), "snapshot");
        // Files that must stay: an external backup and an unrelated file in the updates folder.
        var externalBackup = Touch(Path.Combine(externalDirectory, "my-backup.debk"), "keep");
        var unrelatedUpdateFile = Touch(Path.Combine(updatesDirectory, "keep-me.txt"), "keep");

        int systemClauseCount;
        int contractId;
        using (var context = _fixture.CreateContext())
        {
            systemClauseCount = await context.Clauses.CountAsync(clause => clause.IsSystem);
            Assert.True(systemClauseCount > 0);
            var systemClauseId = await context.Clauses
                .Where(clause => clause.IsSystem)
                .Select(clause => clause.Id)
                .FirstAsync();

            var contract = new Contract
            {
                UserId = 1,
                Title = "PRIVATE CONTRACT TITLE",
                ContractType = "MutualNda",
                Status = ContractStatus.Draft,
                ClientName = "Private Client",
                AssembledText = "PRIVATE CONTRACT BODY",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            };
            context.Contracts.Add(contract);
            await context.SaveChangesAsync();
            contractId = contract.Id;

            context.ContractFields.Add(new ContractField
            {
                ContractId = contractId,
                Key = "party_a",
                Value = "Private Party",
            });
            context.ContractClauses.Add(new ContractClause
            {
                ContractId = contractId,
                ClauseId = systemClauseId,
                Selected = true,
                CustomBodyOverride = "PRIVATE OVERRIDE",
            });
            context.ChatMessages.Add(new ChatMessage
            {
                ContractId = contractId,
                Role = MessageRole.User,
                Content = "PRIVATE CHAT",
                CreatedAt = DateTime.UtcNow,
            });
            context.ContractVersions.Add(new ContractVersion
            {
                ContractId = contractId,
                VersionNumber = 1,
                Text = "PRIVATE VERSION",
                Reason = "draft",
                CreatedAt = DateTime.UtcNow,
            });
            context.GeneratedDocuments.Add(new GeneratedDocument
            {
                ContractId = contractId,
                FilePath = "C:\\Users\\someone\\Private.docx",
                FileType = FileType.Docx,
                GeneratedAt = DateTime.UtcNow,
                Version = 1,
            });
            context.ContractAnalyses.Add(new ContractAnalysis
            {
                ContractId = contractId,
                FileName = "Private review.docx",
                ContractType = "MutualNda",
                ResultJson = "{\"summary\":\"PRIVATE ANALYSIS\"}",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            });
            context.Clauses.Add(new Clause
            {
                ContractType = "MutualNda",
                Category = "Custom",
                Title = "Private custom clause",
                BodyTemplate = "PRIVATE CLAUSE BODY",
                IsSystem = false,
                IsUserDefined = true,
                OwnerUserId = 1,
            });
            context.WizardDrafts.Add(new WizardDraft
            {
                DraftKey = "wizard:private",
                EncryptedPayload = "PRIVATE DRAFT",
                UpdatedAt = DateTime.UtcNow,
            });

            // Put a secret and a paid tier on the local user row to prove they are cleared.
            await context.Set<User>().Where(user => user.Id == 1).ExecuteUpdateAsync(setters => setters
                .SetProperty(user => user.OpenAiApiKeyEncrypted, "PROTECTED-SECRET")
                .SetProperty(user => user.SubscriptionTier, "Pro")
                .SetProperty(user => user.SubscriptionExpiresAt, (DateTime?)DateTime.UtcNow.AddYears(1)));

            await context.SaveChangesAsync();
        }

        var service = new LocalDataResetService(
            _fixture.Provider.GetRequiredService<DraftEngine.Core.Interfaces.IDatabaseContextFactory>(),
            settingsService: null,
            dataDirectory: dataDirectory,
            updatesDirectory: updatesDirectory);

        var result = await service.ResetAsync();

        // Counts.
        Assert.Equal(1, result.ContractsRemoved);
        Assert.Equal(1, result.CustomClausesRemoved);
        Assert.Equal(1, result.WizardDraftsRemoved);
        Assert.Equal(0, result.FilesNotRemoved);
        Assert.True(result.FilesRemoved >= 6);

        // Rows: all user-owned data is gone.
        using (var context = _fixture.CreateContext())
        {
            Assert.Equal(0, await context.Contracts.CountAsync());
            Assert.Equal(0, await context.ContractFields.CountAsync());
            Assert.Equal(0, await context.ContractClauses.CountAsync());
            Assert.Equal(0, await context.ChatMessages.CountAsync());
            Assert.Equal(0, await context.ContractVersions.CountAsync());
            Assert.Equal(0, await context.GeneratedDocuments.CountAsync());
            Assert.Equal(0, await context.ContractAnalyses.CountAsync());
            Assert.Equal(0, await context.WizardDrafts.CountAsync());

            // System clauses stay; custom clauses are gone.
            Assert.Equal(systemClauseCount, await context.Clauses.CountAsync(clause => clause.IsSystem));
            Assert.Equal(0, await context.Clauses.CountAsync(clause => !clause.IsSystem));

            // The single local user row stays, without the secret or paid state.
            var user = await context.Set<User>().SingleAsync();
            Assert.Equal(1, user.Id);
            Assert.Equal(string.Empty, user.OpenAiApiKeyEncrypted);
            Assert.Equal("Free", user.SubscriptionTier);
            Assert.Null(user.SubscriptionExpiresAt);

            // The app can still write a new contract after the reset (no crash, no broken FK).
            context.Contracts.Add(new Contract
            {
                UserId = 1,
                Title = "Fresh start",
                ContractType = "MutualNda",
                Status = ContractStatus.Draft,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            });
            await context.SaveChangesAsync();
            Assert.Equal(1, await context.Contracts.CountAsync());
        }

        // Local files removed.
        Assert.False(File.Exists(settingsFile));
        Assert.False(File.Exists(licenseFile));
        Assert.False(File.Exists(logFile));
        Assert.False(File.Exists(appBackup));
        Assert.False(File.Exists(dbSnapshot));
        Assert.False(File.Exists(preUpdate));

        // External backups and unrelated files in the updates folder stay.
        Assert.True(File.Exists(externalBackup));
        Assert.True(File.Exists(unrelatedUpdateFile));

        // Second reset on the cleaned state is safe and removes nothing more.
        var second = await service.ResetAsync();
        Assert.Equal(1, second.ContractsRemoved);
        Assert.Equal(0, second.CustomClausesRemoved);
        Assert.Equal(0, second.WizardDraftsRemoved);
        Assert.Equal(0, second.FilesRemoved);
        Assert.Equal(0, second.FilesNotRemoved);
        Assert.True(File.Exists(externalBackup));

        try
        {
            Directory.Delete(root, recursive: true);
        }
        catch (IOException)
        {
            // The temp folder is disposable.
        }
    }

    [Fact]
    public void PathHelpers_RecognizeOnlySnapshotNames()
    {
        Assert.True(LocalDataResetPaths.IsPreUpdateSnapshot("pre-update-20260101.db"));
        Assert.True(LocalDataResetPaths.IsPreUpdateSnapshot("PRE-UPDATE-x.DB"));
        Assert.False(LocalDataResetPaths.IsPreUpdateSnapshot("pre-update-20260101.db-wal"));
        Assert.False(LocalDataResetPaths.IsPreUpdateSnapshot("other.db"));

        Assert.True(LocalDataResetPaths.IsDatabaseSnapshot("draftengine.db.backup-20260101"));
        Assert.False(LocalDataResetPaths.IsDatabaseSnapshot("draftengine.db"));
        Assert.False(LocalDataResetPaths.IsDatabaseSnapshot("draftengine.db-wal"));
    }

    private static string Touch(string path, string content)
    {
        File.WriteAllText(path, content);
        return path;
    }
}
