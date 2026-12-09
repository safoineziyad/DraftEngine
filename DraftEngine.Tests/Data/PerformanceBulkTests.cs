using System.Diagnostics;
using DraftEngine.Core.Enums;
using DraftEngine.Core.Models;
using DraftEngine.Core.Services;
using DraftEngine.Data;
using Microsoft.EntityFrameworkCore;
using Xunit.Abstractions;

namespace DraftEngine.Tests.Data;

/// <summary>
/// Bulk performance test for the data layer used by the Contracts List and the contract
/// detail page. 1,000 contracts with clause selections, intake fields and chat messages are
/// loaded through <see cref="ContractService"/> against a file-backed SQLite database (the same
/// provider the desktop app uses), and the load time is compared against the 200 ms budget.
/// </summary>
public class PerformanceBulkTests : IDisposable
{
    /// <summary>Number of contracts seeded before measuring.</summary>
    private const int ContractCount = 1_000;

    /// <summary>Load budget for the Contracts List query.</summary>
    private const double ListBudgetMilliseconds = 200;

    private const int FieldsPerContract = 5;
    private const int ClausesPerContract = 3;
    private const int ChatMessagesPerContract = 2;

    private readonly string _root;
    private readonly string _dbPath;
    private readonly DbContextOptions<DraftEngineDbContext> _options;
    private readonly TestDatabaseContextFactory _factory;
    private readonly ContractService _contracts;
    private readonly ITestOutputHelper _output;
    private readonly int[] _seededClauseIds;

    public PerformanceBulkTests(ITestOutputHelper output)
    {
        _output = output;
        _root = Path.Combine(Path.GetTempPath(), $"draftengine_perf_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_root);
        _dbPath = Path.Combine(_root, "perf.db");

        _options = new DbContextOptionsBuilder<DraftEngineDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;

        using (var context = new DraftEngineDbContext(_options))
        {
            context.Database.Migrate();
        }

        _factory = new TestDatabaseContextFactory(_options);
        _contracts = new ContractService(_factory, new FieldService(_factory));

        using (var context = new DraftEngineDbContext(_options))
        {
            _seededClauseIds = context.Clauses
                .AsNoTracking()
                .OrderBy(clause => clause.Id)
                .Take(ClausesPerContract)
                .Select(clause => clause.Id)
                .ToArray();
        }

        Assert.Equal(ClausesPerContract, _seededClauseIds.Length);
        SeedContracts();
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

    /// <summary>Inserts the bulk data in batches so the test setup stays fast.</summary>
    private void SeedContracts()
    {
        // A realistic contract body: the Contracts List searches AssembledText, so the list
        // query must carry this text. About 4 KB per contract, 1,000 contracts in total.
        var body = string.Concat(Enumerable.Repeat(
            "The Receiving Party shall keep the Confidential Information secret and shall not " +
            "disclose it to any third party without the prior written consent of the Disclosing " +
            "Party. This obligation survives the termination of this Agreement. ",
            25));

        var partiesJson =
            """[{"name":"Atlas Ceramics SARL","address":"12 Rue des Potiers, Casablanca"},""" +
            """{"name":"Rif Trading SARL","address":"45 Avenue Mohammed V, Tangier"}]""";

        var start = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        for (var batchStart = 0; batchStart < ContractCount; batchStart += 100)
        {
            using var context = new DraftEngineDbContext(_options);
            var batch = new List<Contract>();

            for (var index = batchStart; index < batchStart + 100 && index < ContractCount; index++)
            {
                var contract = new Contract
                {
                    UserId = 1,
                    Title = $"Mutual NDA - Bulk Partner {index:D4}",
                    ContractType = "Mutual NDA",
                    ClientName = $"Partner {index:D4}",
                    ClientEmail = $"partner{index:D4}@example.ma",
                    PartiesJson = partiesJson,
                    EffectiveDate = start.AddDays(index),
                    GoverningLaw = "Morocco",
                    GoverningLawCountry = "MA",
                    VenueCity = "Casablanca",
                    TermMonths = 12 + (index % 12),
                    Status = index % 2 == 0 ? ContractStatus.Generated : ContractStatus.Draft,
                    CreatedAt = start.AddHours(index),
                    UpdatedAt = start.AddHours(index).AddMinutes(5),
                    AssembledText = $"Mutual NDA - Bulk Partner {index:D4}\n\n{body}",
                };

                for (var fieldIndex = 0; fieldIndex < FieldsPerContract; fieldIndex++)
                {
                    contract.ContractFields.Add(new ContractField
                    {
                        Key = $"Field{fieldIndex}",
                        Value = $"Value {index}-{fieldIndex}",
                    });
                }

                for (var clauseIndex = 0; clauseIndex < _seededClauseIds.Length; clauseIndex++)
                {
                    contract.ContractClauses.Add(new ContractClause
                    {
                        ClauseId = _seededClauseIds[clauseIndex],
                        Selected = true,
                    });
                }

                for (var messageIndex = 0; messageIndex < ChatMessagesPerContract; messageIndex++)
                {
                    contract.ChatMessages.Add(new ChatMessage
                    {
                        Role = messageIndex % 2 == 0 ? MessageRole.User : MessageRole.Assistant,
                        Content = $"Message {messageIndex} for contract {index:D4}.",
                        CreatedAt = start.AddHours(index),
                    });
                }

                batch.Add(contract);
            }

            context.Contracts.AddRange(batch);
            context.SaveChanges();
        }

        using (var context = new DraftEngineDbContext(_options))
        {
            Assert.Equal(ContractCount, context.Contracts.Count());
            Assert.Equal(ContractCount * ClausesPerContract, context.ContractClauses.Count());
            Assert.Equal(ContractCount * FieldsPerContract, context.ContractFields.Count());
            Assert.Equal(ContractCount * ChatMessagesPerContract, context.ChatMessages.Count());
        }
    }

    [Fact]
    public async Task GetAllAsync_LoadsThousandContracts_UnderBudget()
    {
        // Warm up: the first call includes EF query compilation and model building.
        var warmup = Stopwatch.StartNew();
        var contracts = await _contracts.GetAllAsync(1);
        warmup.Stop();
        Assert.Equal(ContractCount, contracts.Count);

        var samples = new List<double>();
        for (var run = 0; run < 5; run++)
        {
            var stopwatch = Stopwatch.StartNew();
            var loaded = await _contracts.GetAllAsync(1);
            stopwatch.Stop();

            Assert.Equal(ContractCount, loaded.Count);
            Assert.All(loaded, contract => Assert.False(string.IsNullOrEmpty(contract.AssembledText)));
            samples.Add(stopwatch.Elapsed.TotalMilliseconds);
        }

        samples.Sort();
        var best = samples[0];
        var median = samples[samples.Count / 2];

        _output.WriteLine($"GetAllAsync warm-up: {warmup.Elapsed.TotalMilliseconds:F1} ms");
        _output.WriteLine($"GetAllAsync for {ContractCount} contracts: " +
            $"best {best:F1} ms, median {median:F1} ms, " +
            $"runs [{string.Join(", ", samples.Select(sample => sample.ToString("F1")))}]");

        Assert.True(median <= ListBudgetMilliseconds,
            $"BOTTLENECK: GetAllAsync took {median:F1} ms for {ContractCount} contracts " +
            $"(budget {ListBudgetMilliseconds:F0} ms).");
    }

    [Fact]
    public async Task GetByIdAsync_LoadsOneContract_WithRelatedData()
    {
        int id;
        using (var context = new DraftEngineDbContext(_options))
        {
            id = context.Contracts.AsNoTracking().OrderBy(c => c.Id).Select(c => c.Id).First();
        }

        // Warm up: the first call compiles the query.
        Assert.NotNull(await _contracts.GetByIdAsync(id));

        var samples = new List<double>();
        Contract? contract = null;
        for (var run = 0; run < 10; run++)
        {
            var stopwatch = Stopwatch.StartNew();
            contract = await _contracts.GetByIdAsync(id);
            stopwatch.Stop();
            samples.Add(stopwatch.Elapsed.TotalMilliseconds);
        }

        Assert.NotNull(contract);
        Assert.Equal(ClausesPerContract, contract!.ContractClauses.Count);
        Assert.Equal(FieldsPerContract, contract.ContractFields.Count);
        // The clause template comes from the same query (ThenInclude), not a per-row round trip.
        Assert.All(contract.ContractClauses, selection => Assert.NotNull(selection.Clause));

        samples.Sort();
        _output.WriteLine($"GetByIdAsync: best {samples[0]:F1} ms, " +
            $"median {samples[samples.Count / 2]:F1} ms, worst {samples[^1]:F1} ms");

        Assert.True(samples[samples.Count / 2] < 100,
            $"BOTTLENECK: GetByIdAsync took {samples[samples.Count / 2]:F1} ms for one contract.");
    }
}
