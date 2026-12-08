using System.IO;

namespace DraftEngine.App.Tests;

/// <summary>
/// Locates repository folders from the test output directory, so tests that scan XAML sources
/// work whether the build wrote to the default bin folder or to a custom output directory.
/// </summary>
internal static class RepositoryPaths
{
    /// <summary>The DraftEngine.App project folder that holds the XAML sources.</summary>
    public static string AppProject => Path.Combine(RepositoryRoot, "DraftEngine.App");

    /// <summary>The folder holding DraftEngine.sln, found by walking up from the test output.</summary>
    public static string RepositoryRoot
    {
        get
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null)
            {
                if (File.Exists(Path.Combine(directory.FullName, "DraftEngine.sln")))
                {
                    return directory.FullName;
                }

                directory = directory.Parent;
            }

            throw new InvalidOperationException("Could not locate DraftEngine.sln above the test output directory.");
        }
    }
}
