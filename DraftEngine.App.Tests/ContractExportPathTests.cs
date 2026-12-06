using System.IO;
using DraftEngine.App.Services;
using DraftEngine.Core.Enums;
using DraftEngine.Core.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Xunit.Abstractions;

namespace DraftEngine.App.Tests;

/// <summary>
/// Exercises the contract detail export path (real builders, real database, real export
/// history) for both formats, so a regression in the path the Export buttons use is caught.
/// </summary>
public sealed class ContractExportPathTests : IClassFixture<StartupFixture>
{
    private readonly StartupFixture _fixture;
    private readonly ITestOutputHelper _output;

    public ContractExportPathTests(StartupFixture fixture, ITestOutputHelper output)
    {
        _fixture = fixture;
        _output = output;
    }

    [Theory]
    [InlineData(FileType.Pdf, "export.pdf")]
    [InlineData(FileType.Docx, "export.docx")]
    public async Task AppExportPath_BuildsAndRecords(FileType fileType, string fileName)
    {
        var contractId = _fixture.SeedContract();
        var contracts = _fixture.Provider.GetRequiredService<IContractService>();
        var contract = await contracts.GetByIdAsync(contractId);
        Assert.NotNull(contract);

        var path = Path.Combine(_fixture.Directory, fileName);
        string finalPath;
        if (fileType == FileType.Pdf)
        {
            finalPath = await _fixture.Provider.GetRequiredService<IPdfBuilder>()
                .BuildPdfAsync(contract!, contract!.AssembledText!, path);
        }
        else
        {
            finalPath = await _fixture.Provider.GetRequiredService<IDocxBuilder>()
                .BuildDocxAsync(contract!, contract!.AssembledText!, path);
        }

        var recorded = await _fixture.Provider
            .GetRequiredService<DraftEngine.Core.Interfaces.IDocumentExportService>()
            .RecordExportAsync(contractId, finalPath, fileType);

        var info = new FileInfo(finalPath);
        _output.WriteLine($"{fileType}: {finalPath} exists={info.Exists} length={(info.Exists ? info.Length : 0)} version={recorded.Version}");
        Assert.True(info.Exists);
        Assert.True(info.Length > 0);
    }
}
