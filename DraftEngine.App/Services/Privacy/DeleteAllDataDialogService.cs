using System.Windows;
using DraftEngine.App.Views;

namespace DraftEngine.App.Services.Privacy;

/// <inheritdoc />
public sealed class DeleteAllDataDialogService : IDeleteAllDataDialogService
{
    /// <inheritdoc />
    public bool ShowDialog()
    {
        var window = new DeleteAllDataWindow();
        if (Application.Current?.MainWindow is { } owner && !ReferenceEquals(owner, window))
        {
            window.Owner = owner;
            window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }

        return window.ShowDialog() == true;
    }
}
