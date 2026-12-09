using DraftEngine.Analysis;
using DraftEngine.Core.Enums;
using DraftEngine.Core.Models;
using DraftEngine.Core.Services;
using DraftEngine.Data;
using DraftEngine.Documents.Builders;
using Microsoft.EntityFrameworkCore;

namespace DraftEngine.Tests.Data;

/// <summary>
/// Full user workflow against a migrated, file-backed SQLite database: five contracts are
/// created with different types, parties and languages, generated, exported to DOCX and PDF,
/// analyzed, and one of them is deleted again.
/// <para>
/// The test uses the real services (<see cref="ContractService"/>, <see cref="DocumentBuilder"/>,
/// <see cref="DocumentExportService"/>, <see cref="ContractAnalyzer"/>) over a temporary database,
/// so it covers the wiring the application uses at runtime instead of isolated units.
/// </para>
/// </summary>
public class MassiveWorkflowTests : IDisposable
{
    private readonly string _root;
    private readonly string _dbPath;
    private readonly string _exportDir;
    private readonly DbContextOptions<DraftEngineDbContext> _options;
    private readonly TestDatabaseContextFactory _factory;
    private readonly ContractService _contracts;
    private readonly DocumentExportService _exports;
    private readonly DocumentBuilder _builder;

    private sealed record Scenario(
        string DisplayType,
        string CanonicalType,
        string Language,
        string Title,
        string ClientName,
        string ClientEmail,
        string GoverningLaw,
        int TermMonths,
        DateTime EffectiveDate,
        string PartiesJson,
        string ExpectedParty);

    public MassiveWorkflowTests()
    {
        _root = Path.Combine(Path.GetTempPath(), $"draftengine_workflow_{Guid.NewGuid():N}");
        _exportDir = Path.Combine(_root, "exports");
        Directory.CreateDirectory(_exportDir);
        _dbPath = Path.Combine(_root, "workflow.db");

        _options = new DbContextOptionsBuilder<DraftEngineDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;

        _factory = new TestDatabaseContextFactory(_options);
        _contracts = new ContractService(_factory, new FieldService(_factory));
        _exports = new DocumentExportService(_factory);
        _builder = new DocumentBuilder(new DocxBuilder(), new PdfBuilder());
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
        }
        catch
        {
            // A leaked temp folder must not fail the suite.
        }
    }

    private static readonly Scenario[] Scenarios =
    [
        new("Mutual NDA", "MutualNda", "en",
            "Mutual NDA - Atlas Ceramics & Rif Trading",
            "Yassine El Amrani", "yassine@atlas-ceramics.ma", "Morocco", 24,
            new DateTime(2026, 1, 15),
            """[{"name":"Atlas Ceramics SARL","address":"12 Rue des Potiers, Casablanca"},{"name":"Rif Trading SARL","address":"45 Avenue Mohammed V, Tangier"}]""",
            "Atlas Ceramics SARL"),

        new("Consulting Agreement", "ConsultingAgreement", "en",
            "Consulting Agreement - Neoflam Maroc",
            "Salma Bennani", "salma@neoflam.ma", "Morocco", 12,
            new DateTime(2026, 2, 1),
            """[{"name":"Neoflam Maroc SARL","address":"Zone Industrielle, Berrechid"},{"name":"Salma Bennani","address":"Hay Riad, Rabat"}]""",
            "Neoflam Maroc SARL"),

        new("Mutual NDA", "MutualNda", "ar",
            "اتفاقية عدم إفصاح متبادلة - دار الفنون",
            "Karim Alaoui", "karim@dar-founoun.ma", "Morocco", 18,
            new DateTime(2026, 3, 10),
            """[{"name":"دار الفنون","address":"شارع الحسن الثاني، الرباط"},{"name":"شركة الأطلس","address":"زنقة ابن بطوطة، الدار البيضاء"}]""",
            "دار الفنون"),

        new("Mutual NDA", "MutualNda", "ar",
            "اتفاقية عدم إفصاح - دار الأركان",
            "Nadia Chraibi", "nadia@charq-group.ma", "Morocco", 15,
            new DateTime(2026, 4, 5),
            """[{"name":"مجموعة الشرق","address":"طريق الجديدة، الدار البيضاء"},{"name":"نادية الشرايبي","address":"حي النخيل، مراكش"}]""",
            "مجموعة الشرق"),

        new("One-Way NDA", "OneWayNda", "en",
            "One-Way NDA - Fes Digital Studio",
            "Omar Idrissi", "omar@fesdigital.ma", "Morocco", 36,
            new DateTime(2026, 5, 20),
            """[{"name":"Fes Digital Studio","address":"7 Rue Talaa Kebira, Fes"},{"name":"Green Olive Ventures","address":"3 Rue de la Liberte, Fes"}]""",
            "Fes Digital Studio"),

        new("Consulting Agreement", "ConsultingAgreement", "ar",
            "اتفاقية استشارية - سوق المغرب الرقمي",
            "Hind Berrada", "hind@digitalmarket.ma", "Morocco", 12,
            new DateTime(2026, 6, 1),
            """[{"name":"سوق المغرب الرقمي","address":"شارع محمد الخامس، الدار البيضاء"},{"name":"هند برادة","address":"حي الرياض، الرباط"}]""",
            "سوق المغرب الرقمي"),
    ];

    [Fact]
    public async Task FiveContractWorkflow_GenerateExportAnalyzeAndDelete_CompletesWithoutErrors()
    {
        // ---------- Setup: migrate the file-backed database exactly like startup does ----------
        using (var context = new DraftEngineDbContext(_options))
        {
            await context.Database.MigrateAsync();
            Assert.Equal(1, await context.Users.CountAsync());
        }

        var contractIds = new List<int>();
        var exportedFiles = new List<string>();

        // ---------- 1-7. Create, generate and export every contract ----------
        foreach (var scenario in Scenarios)
        {
            int contractId;
            List<int> clauseIds;
            using (var context = new DraftEngineDbContext(_options))
            {
                var ownerId = await context.Users.Select(user => user.Id).SingleAsync();

                clauseIds = await context.Clauses
                    .Where(clause => clause.ContractType == scenario.CanonicalType
                                     && clause.LanguageCode == scenario.Language)
                    .OrderBy(clause => clause.SortOrder)
                    .Select(clause => clause.Id)
                    .ToListAsync();

                var contract = new Contract
                {
                    UserId = ownerId,
                    Title = scenario.Title,
                    ContractType = scenario.DisplayType,
                    ClientName = scenario.ClientName,
                    ClientEmail = scenario.ClientEmail,
                    PartiesJson = scenario.PartiesJson,
                    EffectiveDate = scenario.EffectiveDate,
                    GoverningLaw = scenario.GoverningLaw,
                    TermMonths = scenario.TermMonths,
                    Status = ContractStatus.Draft,
                };

                context.Contracts.Add(contract);
                await context.SaveChangesAsync();
                contractId = contract.Id;
            }

            contractIds.Add(contractId);

            Assert.True(clauseIds.Count > 0,
                $"No seeded clauses for {scenario.DisplayType}/{scenario.Language}.");

            // Generate: template-only, no AI, in the scenario language.
            var assembled = await _contracts.GenerateContractAsync(
                contractId, clauseIds, useAiPolish: false, languageCode: scenario.Language);

            Assert.False(string.IsNullOrWhiteSpace(assembled));
            Assert.True(assembled.Length > 500,
                $"Generated text for '{scenario.Title}' is unexpectedly short ({assembled.Length} chars).");
            Assert.DoesNotContain("{{", assembled);
            Assert.DoesNotContain("}}", assembled);
            Assert.Contains(scenario.ExpectedParty, assembled);

            // Arabic scenarios must render Arabic clause text, not the English fallback.
            if (scenario.Language == "ar")
            {
                Assert.Contains(assembled, character => character >= '؀' && character <= 'ۿ');
                Assert.DoesNotContain("This Agreement is governed by the laws", assembled);
            }

            // The assembled text is persisted, with the generation timestamp.
            using (var context = new DraftEngineDbContext(_options))
            {
                var stored = await context.Contracts.AsNoTracking()
                    .SingleAsync(contract => contract.Id == contractId);
                Assert.Equal(assembled, stored.AssembledText);
                Assert.NotNull(stored.LastGeneratedAt);
                Assert.Equal(ContractStatus.Generated, stored.Status);
            }

            // Export the same contract text to DOCX and PDF and check the files on disk.
            var safeName = $"{scenario.CanonicalType}-{scenario.Language}-{contractId}";
            var docxPath = Path.Combine(_exportDir, safeName + ".docx");
            var pdfPath = Path.Combine(_exportDir, safeName + ".pdf");

            using (var context = new DraftEngineDbContext(_options))
            {
                var contract = await context.Contracts.AsNoTracking()
                    .SingleAsync(entity => entity.Id == contractId);

                await _builder.BuildDocxAsync(contract, assembled, docxPath);
                await _builder.BuildPdfAsync(contract, assembled, pdfPath);
            }

            foreach (var path in new[] { docxPath, pdfPath })
            {
                Assert.True(File.Exists(path), $"Expected export file was not created: {path}");
                Assert.True(new FileInfo(path).Length > 0, $"Export file is empty: {path}");
                exportedFiles.Add(path);
            }

            var docxRecord = await _exports.RecordExportAsync(contractId, docxPath, FileType.Docx);
            var pdfRecord = await _exports.RecordExportAsync(contractId, pdfPath, FileType.Pdf);
            Assert.Equal(1, docxRecord.Version);
            Assert.Equal(2, pdfRecord.Version);
        }

        Assert.Equal(6, contractIds.Count);
        Assert.Equal(12, exportedFiles.Count);

        // ---------- 5. Analysis must not crash on a generated document ----------
        var document = await DocumentImporter.ImportAsync(exportedFiles[0]);

        Assert.False(string.IsNullOrWhiteSpace(document.Text));
        Assert.True(document.HasTextLayer);

        var analysis = await new ContractAnalyzer().AnalyzeAsync(
            document,
            new AnalysisOptions { ContractType = "MutualNda" });

        Assert.NotNull(analysis);
        Assert.NotNull(analysis.Findings);
        Assert.NotNull(analysis.Statistics);
        Assert.True(analysis.Statistics.ParagraphCount > 0);
        Assert.False(string.IsNullOrWhiteSpace(AnalysisResult.Disclaimer));

        // ---------- 8. Delete one contract; cascade must work without an FK exception ----------
        var victim = contractIds[2];
        await _contracts.DeleteAsync(victim);

        using (var context = new DraftEngineDbContext(_options))
        {
            Assert.False(await context.Contracts.AnyAsync(contract => contract.Id == victim));
            Assert.False(await context.ContractClauses.AnyAsync(clause => clause.ContractId == victim));
            Assert.False(await context.ContractFields.AnyAsync(field => field.ContractId == victim));
            Assert.False(await context.GeneratedDocuments.AnyAsync(entry => entry.ContractId == victim));
            Assert.False(await context.ContractVersions.AnyAsync(version => version.ContractId == victim));
            Assert.False(await context.ChatMessages.AnyAsync(message => message.ContractId == victim));

            // No orphaned rows and no broken foreign keys anywhere in the database.
            Assert.Empty(await context.Database.SqlQueryRaw<string>("PRAGMA foreign_key_check;").ToListAsync());
        }

        // The other four contracts and their exports are untouched.
        using (var context = new DraftEngineDbContext(_options))
        {
            Assert.Equal(5, await context.Contracts.CountAsync());
            Assert.Equal(10, await context.GeneratedDocuments.CountAsync());
        }

        // Deletion is idempotent: a second delete of the same contract does not throw.
        await _contracts.DeleteAsync(victim);
    }

    [Theory]
    [InlineData("OneWayNda")]
    [InlineData("IndependentContractorAgreement")]
    [InlineData("ConsultingAgreement")]
    public async Task ArabicClauseTemplates_ExistForEveryContractType(string contractType)
    {
        using var context = new DraftEngineDbContext(_options);
        await context.Database.MigrateAsync();

        var clauses = await context.Clauses
            .Where(clause => clause.ContractType == contractType && clause.LanguageCode == "ar")
            .OrderBy(clause => clause.SortOrder)
            .ToListAsync();

        Assert.Equal(10, clauses.Count);
        Assert.All(clauses, clause =>
        {
            Assert.False(clause.IsArchived);
            Assert.False(string.IsNullOrWhiteSpace(clause.Title));
            Assert.False(string.IsNullOrWhiteSpace(clause.BodyTemplate));
            Assert.DoesNotContain("Confidential Information means", clause.BodyTemplate);
        });
        Assert.Contains(clauses, clause => clause.Category == "Governing Law");
    }
}
