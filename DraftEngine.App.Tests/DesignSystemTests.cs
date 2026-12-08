using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace DraftEngine.App.Tests;

/// <summary>
/// Guards the design system at the source level: no view may re-introduce a rounded corner
/// above 2px or override the 32px control height with a view-local value. Without this, the
/// tokens in Themes/Styles.xaml are advisory only.
/// </summary>
public sealed class DesignSystemTests
{
    private static readonly (string Pattern, string Rule)[] Banned =
    [
        (@"CornerRadius=""[3-9][0-9]*""", "corner radius greater than 2px"),
        (@"Height=""36""", "a 36px control height (32px is the standard)"),
        (@"MinHeight=""40""", "a 40px minimum control height (32px is the standard)"),
    ];

    [Fact]
    public void Xaml_ContainsNoViewLocalDesignOverrides()
    {
        var root = RepositoryPaths.AppProject;
        var offenders = new List<string>();

        foreach (var file in Directory.GetFiles(root, "*.xaml", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal) ||
                file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            {
                continue;
            }

            var text = File.ReadAllText(file);
            foreach (var (pattern, rule) in Banned)
            {
                foreach (Match match in Regex.Matches(text, pattern))
                {
                    offenders.Add($"{Path.GetFileName(file)}: {match.Value} — {rule}");
                }
            }
        }

        Assert.Empty(offenders);
    }
}
