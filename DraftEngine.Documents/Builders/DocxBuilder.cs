using System.Diagnostics;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using DraftEngine.Core.Interfaces;
using DraftEngine.Core.Models;

namespace DraftEngine.Documents.Builders;

/// <summary>
/// DOCX document builder using the Open XML SDK. Renders a title page, numbered clause
/// headings, justified Georgia body text, a signature block, and a "page X of Y" footer.
/// Arabic contracts are rendered right-to-left with an Arabic-capable font.
/// </summary>
public class DocxBuilder : IDocxBuilder
{
    private const string BodyFont = "Georgia";
    private const string ArabicBodyFont = "Arial";
    private const int BodyFontSizeHalfPoints = 22; // 11pt.
    private const int HeadingFontSizeHalfPoints = 24; // 12pt.
    private const int TitleFontSizeHalfPoints = 56; // 28pt.
    private const int FooterFontSizeHalfPoints = 18; // 9pt.
    private const uint UsLetterWidthTwips = 12240U;
    private const uint UsLetterHeightTwips = 15840U;
    private const int PageMarginTwips = 1440;
    private const uint HeaderFooterTwips = 720U;

    public async Task<string> BuildDocxAsync(Contract contract, string fullContractText, string outputPath)
        => await BuildDocxAsync(contract, fullContractText, outputPath, includeWatermark: false);

    public async Task<string> BuildDocxAsync(
        Contract contract,
        string fullContractText,
        string outputPath,
        bool includeWatermark)
    {
        ArgumentNullException.ThrowIfNull(contract);
        ArgumentNullException.ThrowIfNull(fullContractText);
        ArgumentNullException.ThrowIfNull(outputPath);
        if (string.IsNullOrWhiteSpace(outputPath))
        {
            throw new ArgumentException("Output path must not be empty.", nameof(outputPath));
        }

        var title = DocumentDefaults.NormalizeTitle(contract.Title);
        // The assembled text ends with the registry signature block. Strip it here because the
        // builder renders its own role-labelled signature block after the clauses.
        var segments = ContractTextParser.ParseBody(fullContractText);
        var parties = ContractParties.ToDisplayText(contract.PartiesJson);
        var signatures = ContractParties.GetSignatureNames(contract);
        var isArabic = DocumentDefaults.IsArabicDocument(fullContractText);

        if (string.IsNullOrWhiteSpace(fullContractText))
        {
            // Keep exporting a safe title/signature document instead of failing the user's export.
            Trace.TraceWarning(
                "Contract text is empty; generating a DOCX with the title page and signature block only.");
        }

        try
        {
            await Task.Run(() =>
                DocumentFileWriter.WriteAtomically(outputPath, tempPath =>
                {
                    WriteDocument(
                        contract, title, segments, parties, signatures, isArabic, tempPath, includeWatermark);
                    DocumentFileWriter.ValidateDocx(tempPath);
                }));
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                $"Failed to generate the DOCX document '{title}' at '{outputPath}'. " +
                "No existing file was modified.",
                ex);
        }

        return outputPath;
    }

    private static void WriteDocument(
        Contract contract,
        string title,
        IReadOnlyList<ContractSegment> segments,
        string parties,
        SignatureNames signatures,
        bool isArabic,
        string outputPath,
        bool includeWatermark)
    {
        using var document = WordprocessingDocument.Create(outputPath, WordprocessingDocumentType.Document);
        var mainPart = document.AddMainDocumentPart();
        mainPart.Document = new Document(new Body());
        var body = mainPart.Document.Body!;

        AppendTitlePage(body, contract, title, parties, isArabic);
        body.AppendChild(new Paragraph(new Run(new Break { Type = BreakValues.Page })));

        AppendContractBody(body, segments, isArabic);
        AppendSignatureBlock(body, signatures, isArabic);

        AppendFooter(mainPart, body, includeWatermark);
        mainPart.Document.Save();
    }

    private static void AppendTitlePage(
        Body body,
        Contract contract,
        string title,
        string parties,
        bool isArabic)
    {
        var titleParagraph = new Paragraph(
            NewParagraphProperties(isArabic, JustificationValues.Center, spacingAfter: "600"),
            NewRun(title, TitleFontSizeHalfPoints, isArabic, bold: true));
        body.AppendChild(titleParagraph);

        AppendDetail(body, "Parties", parties, isArabic);
        AppendDetail(body, "Client", contract.ClientName, isArabic);
        AppendDetail(body, "Email", contract.ClientEmail, isArabic);
        AppendDetail(
            body,
            "Effective Date",
            DocumentDefaults.FormatEffectiveDate(contract.EffectiveDate, isArabic),
            isArabic);
        AppendDetail(
            body,
            "Governing Law",
            DocumentDefaults.OrNotApplicable(contract.GoverningLaw, isArabic),
            isArabic);
        AppendDetail(body, "Term", DocumentDefaults.FormatTerm(contract.TermMonths, isArabic), isArabic);
        AppendDetail(
            body,
            "Contract Type",
            DocumentDefaults.FormatContractType(contract.ContractType, isArabic),
            isArabic);
    }

    private static void AppendDetail(Body body, string label, string value, bool isArabic)
    {
        body.AppendChild(new Paragraph(
            NewParagraphProperties(
                isArabic,
                isArabic ? JustificationValues.Right : null,
                spacingAfter: "120"),
            NewRun($"{label}: ", BodyFontSizeHalfPoints, isArabic, bold: true),
            NewRun(value, BodyFontSizeHalfPoints, isArabic)));
    }

    private static void AppendContractBody(
        Body body,
        IReadOnlyList<ContractSegment> segments,
        bool isArabic)
    {
        foreach (var segment in segments)
        {
            if (segment.IsHeading)
            {
                body.AppendChild(new Paragraph(
                    NewParagraphProperties(
                        isArabic,
                        isArabic ? JustificationValues.Right : null,
                        spacingBefore: "280",
                        spacingAfter: "120",
                        keepNext: true),
                    NewRun(segment.Text, HeadingFontSizeHalfPoints, isArabic, bold: true)));
            }
            else
            {
                body.AppendChild(new Paragraph(
                    NewParagraphProperties(
                        isArabic,
                        isArabic ? JustificationValues.Right : JustificationValues.Both,
                        spacingAfter: "120",
                        lineSpacing: "276"),
                    NewRun(segment.Text, BodyFontSizeHalfPoints, isArabic)));
            }
        }
    }

    private static void AppendSignatureBlock(Body body, SignatureNames signatures, bool isArabic)
    {
        body.AppendChild(new Paragraph(
            NewParagraphProperties(
                isArabic,
                isArabic ? JustificationValues.Right : null,
                spacingBefore: "600"),
            NewRun(
                isArabic ? DocumentDefaults.ArabicWitnessClause : DocumentDefaults.WitnessClause,
                BodyFontSizeHalfPoints,
                isArabic)));

        AppendSignatureLine(body, signatures.LeftName, signatures.RightName, isArabic);
        AppendSignatureLine(body, "Date", "Date", isArabic);
    }

    private static void AppendSignatureLine(
        Body body,
        string leftLabel,
        string rightLabel,
        bool isArabic)
    {
        body.AppendChild(new Paragraph(
            NewParagraphProperties(
                isArabic,
                isArabic ? JustificationValues.Right : null,
                spacingBefore: "480",
                spacingAfter: "60"),
            NewRun("________________________________", BodyFontSizeHalfPoints, isArabic),
            NewRun(new string(' ', 12), BodyFontSizeHalfPoints, isArabic),
            NewRun("________________________________", BodyFontSizeHalfPoints, isArabic)));
        body.AppendChild(new Paragraph(
            NewParagraphProperties(
                isArabic,
                isArabic ? JustificationValues.Right : null,
                spacingAfter: "120"),
            NewRun(leftLabel, BodyFontSizeHalfPoints, isArabic),
            NewRun(new string(' ', 12), BodyFontSizeHalfPoints, isArabic),
            NewRun(rightLabel, BodyFontSizeHalfPoints, isArabic)));
    }

    private static ParagraphProperties NewParagraphProperties(
        bool isArabic,
        JustificationValues? alignment = null,
        string? spacingBefore = null,
        string? spacingAfter = null,
        string? lineSpacing = null,
        bool keepNext = false)
    {
        var properties = new ParagraphProperties();
        if (keepNext)
        {
            properties.AppendChild(new KeepNext());
        }

        // w:bidi switches the paragraph's base direction to right-to-left. Child order follows
        // the WordprocessingML schema: bidi, spacing, then jc.
        if (isArabic)
        {
            properties.AppendChild(new BiDi());
        }

        if (spacingBefore is not null || spacingAfter is not null || lineSpacing is not null)
        {
            var spacing = new SpacingBetweenLines();
            if (spacingBefore is not null)
            {
                spacing.Before = spacingBefore;
            }

            if (spacingAfter is not null)
            {
                spacing.After = spacingAfter;
            }

            if (lineSpacing is not null)
            {
                spacing.Line = lineSpacing;
                spacing.LineRule = LineSpacingRuleValues.Auto;
            }

            properties.AppendChild(spacing);
        }

        if (alignment is not null)
        {
            properties.AppendChild(new Justification { Val = alignment.Value });
        }

        return properties;
    }

    private static void AppendFooter(MainDocumentPart mainPart, Body body, bool includeWatermark)
    {
        var footerPart = mainPart.AddNewPart<FooterPart>();
        var footerParagraph = new Paragraph(
            new ParagraphProperties(new Justification { Val = JustificationValues.Center }));

        if (includeWatermark)
        {
            footerParagraph.Append(
                NewRun("DraftEngine Free | ", FooterFontSizeHalfPoints, isArabic: false, bold: true));
        }

        footerParagraph.Append(NewRun("Page ", FooterFontSizeHalfPoints, isArabic: false));
        AppendField(footerParagraph, "PAGE", "1");
        footerParagraph.Append(NewRun(" of ", FooterFontSizeHalfPoints, isArabic: false));
        AppendField(footerParagraph, "NUMPAGES", "1");

        footerPart.Footer = new Footer(footerParagraph);
        footerPart.Footer.Save();

        var sectionProperties = new SectionProperties(
            new FooterReference { Type = HeaderFooterValues.Default, Id = mainPart.GetIdOfPart(footerPart) },
            new PageSize { Width = UsLetterWidthTwips, Height = UsLetterHeightTwips },
            new PageMargin
            {
                Top = PageMarginTwips,
                Bottom = PageMarginTwips,
                Left = PageMarginTwips,
                Right = PageMarginTwips,
                Header = HeaderFooterTwips,
                Footer = HeaderFooterTwips
            });
        // Section properties must be the last child of the body; the body is handed in
        // by WriteDocument (MainDocumentPart.Document is nullable in OpenXml 3.5+).
        body.AppendChild(sectionProperties);
    }

    private static void AppendField(Paragraph paragraph, string fieldCode, string placeholder)
    {
        paragraph.Append(new Run(new FieldChar { FieldCharType = FieldCharValues.Begin }));
        paragraph.Append(new Run(new FieldCode(fieldCode) { Space = SpaceProcessingModeValues.Preserve }));
        paragraph.Append(new Run(new FieldChar { FieldCharType = FieldCharValues.Separate }));
        paragraph.Append(NewRun(placeholder, FooterFontSizeHalfPoints, isArabic: false));
        paragraph.Append(new Run(new FieldChar { FieldCharType = FieldCharValues.End }));
    }

    private static Run NewRun(string text, int fontSizeHalfPoints, bool isArabic, bool bold = false)
    {
        var font = isArabic ? ArabicBodyFont : BodyFont;
        var runProperties = new RunProperties(
            new RunFonts { Ascii = font, HighAnsi = font, EastAsia = font, ComplexScript = font });
        if (bold)
        {
            runProperties.AppendChild(new Bold());
            runProperties.AppendChild(new BoldComplexScript());
        }

        runProperties.AppendChild(new FontSize { Val = fontSizeHalfPoints.ToString() });
        runProperties.AppendChild(new FontSizeComplexScript { Val = fontSizeHalfPoints.ToString() });
        if (isArabic)
        {
            runProperties.AppendChild(new RightToLeftText());
        }

        return new Run(runProperties, new Text(text) { Space = SpaceProcessingModeValues.Preserve });
    }
}
