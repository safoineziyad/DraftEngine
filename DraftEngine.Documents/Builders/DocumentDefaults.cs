using System.Globalization;
using DraftEngine.Core.Models.ContractTypes;

namespace DraftEngine.Documents.Builders;

/// <summary>
/// Text shared by the DOCX and PDF builders. Keeping these values in one place ensures both
/// formats render the same fallback text and makes the wording easy to change in one spot.
/// </summary>
internal static class DocumentDefaults
{
    private static readonly CultureInfo ArabicCulture = new("ar");

    /// <summary>Title used when <c>Contract.Title</c> is null, empty or whitespace.</summary>
    internal const string DefaultContractTitle = "Contract";

    /// <summary>Placeholder for optional contract metadata that was not supplied.</summary>
    internal const string NotApplicable = "N/A";

    /// <summary>Arabic placeholder for optional contract metadata that was not supplied.</summary>
    internal const string ArabicNotApplicable = "غير متوفر";

    /// <summary>Execution sentence printed directly above the signature block.</summary>
    internal const string WitnessClause =
        "IN WITNESS WHEREOF, the parties have executed this Agreement as of the Effective Date.";

    /// <summary>Arabic execution sentence printed directly above the signature block.</summary>
    internal const string ArabicWitnessClause =
        "وإشهاداً على ذلك، وقّع الطرفان على هذه الاتفاقية اعتباراً من تاريخ النفاذ.";

    /// <summary>Generic first signatory label used when no party data can be read.</summary>
    internal const string FallbackFirstParty = "Party A";

    /// <summary>Generic second signatory label used when no counterparty can be identified.</summary>
    internal const string FallbackSecondParty = "Party B";

    /// <summary>Returns true when the UI culture or contract text indicates Arabic (RTL) output.</summary>
    internal static bool IsArabicDocument(string? fullContractText)
    {
        if (string.Equals(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName, "ar", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (string.IsNullOrEmpty(fullContractText))
        {
            return false;
        }

        foreach (var ch in fullContractText)
        {
            if ((ch >= '\u0600' && ch <= '\u06FF') ||
                (ch >= '\u0750' && ch <= '\u077F') ||
                (ch >= '\u08A0' && ch <= '\u08FF') ||
                (ch >= '\uFB50' && ch <= '\uFDFF') ||
                (ch >= '\uFE70' && ch <= '\uFEFF'))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Trims a title and falls back to <see cref="DefaultContractTitle"/> when blank.</summary>
    internal static string NormalizeTitle(string? title) =>
        string.IsNullOrWhiteSpace(title) ? DefaultContractTitle : title.Trim();

    /// <summary>Trims an optional value and falls back to <see cref="NotApplicable"/> when blank.</summary>
    internal static string OrNotApplicable(string? value, bool isArabic = false) =>
        string.IsNullOrWhiteSpace(value)
            ? (isArabic ? ArabicNotApplicable : NotApplicable)
            : value.Trim();

    /// <summary>
    /// Renders the contract type's human-readable name on the title page. Stored values may be
    /// the canonical registry id ("MutualNda") or a legacy display name, so resolve through the
    /// registry instead of printing the raw key.
    /// </summary>
    internal static string FormatContractType(string? contractType, bool isArabic = false) =>
        string.IsNullOrWhiteSpace(contractType)
            ? (isArabic ? ArabicNotApplicable : NotApplicable)
            : ContractTypeRegistry.GetByDisplayName(contractType).DisplayName;

    /// <summary>Formats the effective date, using Arabic month names when <paramref name="isArabic"/> is true.</summary>
    internal static string FormatEffectiveDate(DateTime? effectiveDate, bool isArabic = false)
    {
        if (effectiveDate is null)
        {
            return isArabic ? ArabicNotApplicable : NotApplicable;
        }

        return isArabic
            ? effectiveDate.Value.ToString("dd MMMM yyyy", ArabicCulture)
            : effectiveDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    /// <summary>Formats the term in months, or N/A when it is unset.</summary>
    internal static string FormatTerm(int termMonths, bool isArabic = false)
    {
        if (termMonths <= 0)
        {
            return isArabic ? ArabicNotApplicable : NotApplicable;
        }

        return isArabic
            ? string.Format(ArabicCulture, "{0} شهر", termMonths)
            : $"{termMonths} month(s)";
    }
}
