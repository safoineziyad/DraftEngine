using System;
using System.Windows;
using System.Windows.Controls;

namespace DraftEngine.App.Views;

/// <summary>
/// Modal confirmation for "Delete all local data". The delete button stays disabled until
/// the user types DELETE in the confirmation box.
/// </summary>
public partial class DeleteAllDataWindow : Window
{
    private const string ConfirmPhrase = "DELETE";

    /// <summary>Creates the confirmation window.</summary>
    public DeleteAllDataWindow()
    {
        InitializeComponent();
    }

    private void OnConfirmTextChanged(object sender, TextChangedEventArgs e)
    {
        DeleteButton.IsEnabled = string.Equals(
            DeleteConfirmBox.Text?.Trim(),
            ConfirmPhrase,
            StringComparison.Ordinal);
    }

    private void OnCancelClick(object sender, RoutedEventArgs e) => DialogResult = false;

    private void OnDeleteClick(object sender, RoutedEventArgs e)
    {
        if (!string.Equals(DeleteConfirmBox.Text?.Trim(), ConfirmPhrase, StringComparison.Ordinal))
        {
            return;
        }

        DialogResult = true;
    }
}
