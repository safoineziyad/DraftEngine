using System.IO;
using System.Linq;
using DraftEngine.App.Configuration;
using DraftEngine.App.Services;
using DraftEngine.Core.Enums;
using DraftEngine.Core.Interfaces;
using DraftEngine.Core.Models;
using DraftEngine.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit.Abstractions;
using CoreExportService = DraftEngine.Core.Services.IDocumentExportService;

namespace DraftEngine.App.Tests;

/// <summary>
/// End-to-end stress test against the REAL user profile: the production database in
/// %APPDATA%\DraftEngine and the real export folder requested for manual review.
/// Ten contracts cover all four contract types and all four languages (en, fr, ar, es),
/// are generated, edited, and exported to DOCX and PDF as actual files on disk.
/// </summary>
public sealed class FullSystemStressTest
{
    private const int ExpectedContracts = 10;
    private const int ExpectedFilesPerContract = 2;

    private static readonly string ExportFolder = Path.Combine(
        @"C:\Users\Zbook\Desktop\ziyad_Zbook\programming\Draft_Engine_full_folders\Draft-exportation test",
        "freebuff-testing");

    private readonly ITestOutputHelper _output;

    public FullSystemStressTest(ITestOutputHelper output)
    {
        _output = output;
    }

    private sealed record Scenario(
        string DisplayType,
        string CanonicalType,
        string Language,
        string Title,
        string Party1,
        string Party1Address,
        string Party2,
        string Party2Address);

    private static readonly Scenario[] Scenarios =
    [
        new("Mutual NDA", "MutualNda", "en",
            "Stress Mutual NDA - Casablanca Finance Lab",
            "Casablanca Finance Lab SARL", "12 Boulevard Zerktouni, Casablanca",
            "Atlas Capital Partners", "8 Rue Ibn Sina, Rabat"),
        new("Mutual NDA", "MutualNda", "ar",
            "اتفاقية سرية متبادلة - مختبر الدار البيضاء المالي",
            "مختبر الدار البيضاء المالي", "12 شارع الزرقطوني، الدار البيضاء",
            "شركة أطلس للاستثمار", "8 زنقة ابن سينا، الرباط"),
        new("Mutual NDA", "MutualNda", "fr",
            "Accord de confidentialite - Laboratoire de Fes",
            "Laboratoire de Fes SARL", "5 Avenue Hassan II, Fes",
            "Groupe Rif Numerique", "22 Rue de la Liberte, Fes"),
        new("One-Way NDA", "OneWayNda", "es",
            "Acuerdo de confidencialidad - Marrakech Data",
            "Marrakech Data Studio", "3 Rue Yougoslavie, Marrakech",
            "Sahara Cloud Ventures", "17 Avenue Mohammed VI, Marrakech"),
        new("One-Way NDA", "OneWayNda", "en",
            "Stress One-Way NDA - Tangier Port Systems",
            "Tangier Port Systems", "9 Route de Rabat, Tangier",
            "Iberia Logistics SL", "4 Calle Mayor, Madrid"),
        new("One-Way NDA", "OneWayNda", "ar",
            "اتفاقية سرية أحادية - أنظمة ميناء طنجة",
            "أنظمة ميناء طنجة", "9 طريق الرباط، طنجة",
            "شركة إيبيريا للوجستيك", "4 شارع مايور، مدريد"),
        new("Independent Contractor Agreement", "IndependentContractorAgreement", "en",
            "Stress Contractor Agreement - Agadir Design Guild",
            "Agadir Design Guild", "6 Rue de la Plage, Agadir",
            "Youssef Amrani", "21 Quartier Founty, Agadir"),
        new("Independent Contractor Agreement", "IndependentContractorAgreement", "ar",
            "اتفاقية مقاول مستقل - نقابة تصميم أكادير",
            "نقابة تصميم أكادير", "6 شارع الشاطئ، أكادير",
            "يوسف العمراني", "21 حي فونتي، أكادير"),
        new("Consulting Agreement", "ConsultingAgreement", "en",
            "Stress Consulting Agreement - Oujda Growth Advisors",
            "Oujda Growth Advisors", "11 Boulevard Mohammed V, Oujda",
            "Salma El Idrissi", "2 Rue des Oliviers, Oujda"),
        new("Consulting Agreement", "ConsultingAgreement", "fr",
            "Contrat de conseil - Oujda Growth Advisors",
            "Oujda Growth Advisors", "11 Boulevard Mohammed V, Oujda",
            "Salma El Idrissi", "2 Rue des Oliviers, Oujda")
    ];

    [Fact]
    public async Task TenContracts_FourLanguages_FourTypes_WriteRealFilesToExportFolder()
    {
        // ---------- Real user profile: %APPDATA%\DraftEngine, exactly like the app ----------
        var dataDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "DraftEngine");
        Directory.CreateDirectory(dataDirectory);
        Environment.SetEnvironmentVariable("DRAFTENGINE_DATA_DIR", dataDirectory);

        Directory.CreateDirectory(ExportFolder);

        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
            .AddEnvironmentVariables()
            .Build();

        var options = AppOptions.Load(configuration);
        // This stress test covers generation, editing and export for every contract type,
        // independent of plan gating. Run it with licensing off.
        options.Features.LicensingEnabled = false;
        Assert.Contains(dataDirectory, options.Data.ConnectionString, StringComparison.OrdinalIgnoreCase);

        var services = new ServiceCollection();
        services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.Warning));
        services.AddDraftEngine(options);

        await using var provider = services.BuildServiceProvider();

        // Applies pending migrations to the real database, as app startup does.
        DatabaseService.EnsureDatabaseCreated(provider);

        var contracts = provider.GetRequiredService<IContractService>();
        var edits = provider.GetRequiredService<IContractEditService>();
        var documents = provider.GetRequiredService<IDocumentBuilder>();
        var exportRecords = provider.GetRequiredService<CoreExportService>();
        var databaseFactory = provider.GetRequiredService<IDatabaseContextFactory>();

        var aiConfigured = !string.IsNullOrWhiteSpace(options.OpenAi.ApiKey);
        _output.WriteLine(aiConfigured
            ? "AI key found: generation uses AI polish."
            : "No AI key: generation uses clause templates (AI polish skipped).");

        int ownerId;
        using (var database = (DraftEngineDbContext)databaseFactory.CreateContext())
        {
            ownerId = await database.Users.Select(user => user.Id).FirstAsync();
        }

        var createdIds = new List<int>();
        foreach (var scenario in Scenarios)
        {
            List<int> clauseIds;
            using (var database = (DraftEngineDbContext)databaseFactory.CreateContext())
            {
                clauseIds = await database.Clauses
                    .Where(clause => clause.ContractType == scenario.CanonicalType
                                     && clause.LanguageCode == scenario.Language)
                    .OrderBy(clause => clause.SortOrder)
                    .Select(clause => clause.Id)
                    .ToListAsync();

                if (clauseIds.Count == 0)
                {
                    // French and Spanish have no localized clause seed yet: use English clauses.
                    clauseIds = await database.Clauses
                        .Where(clause => clause.ContractType == scenario.CanonicalType
                                         && clause.LanguageCode == "en")
                        .OrderBy(clause => clause.SortOrder)
                        .Select(clause => clause.Id)
                        .ToListAsync();
                }
            }

            Assert.NotEmpty(clauseIds);

            var contract = await contracts.CreateAsync(new Contract
            {
                UserId = ownerId,
                Title = scenario.Title,
                ContractType = scenario.DisplayType,
                ClientName = scenario.Party1,
                ClientEmail = "stress@draftengine.local",
                PartiesJson =
                    $"[{{\"name\":\"{scenario.Party1}\",\"address\":\"{scenario.Party1Address}\"}}," +
                    $"{{\"name\":\"{scenario.Party2}\",\"address\":\"{scenario.Party2Address}\"}}]",
                EffectiveDate = new DateTime(2026, 12, 9),
                GoverningLaw = "Morocco",
                GoverningLawCountry = "MA",
                VenueCountry = "MA",
                VenueCity = "Casablanca",
                TermMonths = 24,
                Status = ContractStatus.Draft,
            });

            createdIds.Add(contract.Id);

            var generated = await contracts.GenerateContractAsync(
                contract.Id, clauseIds, useAiPolish: aiConfigured, languageCode: scenario.Language);

            Assert.False(string.IsNullOrWhiteSpace(generated));
            Assert.True(generated.Length > 300, $"Generated text too short for '{scenario.Title}'.");
            Assert.DoesNotContain("{{", generated);

            // Edit: update the title and add an amendment paragraph to the stored text.
            var amendment = scenario.Language switch
            {
                "ar" => "تعديل: أضيف هذا البند بعد المراجعة القانونية.",
                "fr" => "Avenant : cette clause a ete ajoutee apres la revue juridique.",
                "es" => "Enmienda: esta clausula se anadio tras la revision legal.",
                _ => "Amendment: this clause was added after the legal review."
            };

            var editedContract = await edits.UpdateContractAsync(contract.Id, current =>
            {
                current.Title = scenario.Title + " (edited)";
                current.AssembledText = current.AssembledText + Environment.NewLine + amendment + Environment.NewLine;
            });

            Assert.NotNull(editedContract);

            using var database2 = (DraftEngineDbContext)databaseFactory.CreateContext();
            var stored = await database2.Contracts.AsNoTracking().SingleAsync(c => c.Id == contract.Id);
            Assert.Contains(amendment, stored.AssembledText);

            // Export both formats to the requested real folder.
            var baseName = $"DraftEngine-Stress-{createdIds.Count:00}-{scenario.CanonicalType}-{scenario.Language}-{contract.Id}";
            var docxPath = Path.Combine(ExportFolder, baseName + ".docx");
            var pdfPath = Path.Combine(ExportFolder, baseName + ".pdf");

            await documents.BuildDocxAsync(stored, stored.AssembledText, docxPath);
            await documents.BuildPdfAsync(stored, stored.AssembledText, pdfPath);

            foreach (var path in new[] { docxPath, pdfPath })
            {
                Assert.True(File.Exists(path), $"Export file missing: {path}");
                Assert.True(new FileInfo(path).Length > 0, $"Export file empty: {path}");
            }

            await exportRecords.RecordExportAsync(contract.Id, docxPath, FileType.Docx);
            await exportRecords.RecordExportAsync(contract.Id, pdfPath, FileType.Pdf);
        }

        Assert.Equal(ExpectedContracts, createdIds.Count);
        Assert.Equal(ExpectedContracts * ExpectedFilesPerContract, createdIds.SelectMany(id =>
            Directory.GetFiles(ExportFolder, $"DraftEngine-Stress-*-{id}.docx")
                .Concat(Directory.GetFiles(ExportFolder, $"DraftEngine-Stress-*-{id}.pdf"))).Count());

        var produced = Directory.GetFiles(ExportFolder, "DraftEngine-Stress-*");
        _output.WriteLine($"Export folder: {ExportFolder}");
        _output.WriteLine($"Stress contract ids: {string.Join(", ", createdIds)}");
        _output.WriteLine($"Stress files written: {produced.Length}");

        Assert.True(produced.Length >= ExpectedContracts * ExpectedFilesPerContract,
            $"Only {produced.Length} stress files found in {ExportFolder}.");
        Assert.Equal(4, Scenarios.Select(scenario => scenario.Language).Distinct().Count());
        Assert.Equal(4, Scenarios.Select(scenario => scenario.CanonicalType).Distinct().Count());
    }
}
