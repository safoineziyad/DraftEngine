using System;
using System.Windows;
using DraftEngine.App.Views;

namespace DraftEngine.App.Services.Licensing;

/// <summary>
/// WPF implementation of <see cref="ILicenseActivationDialogService"/>: shows
/// <see cref="LicenseActivationWindow"/> as a modal dialog owned by the main window.
/// It performs no network call.
/// </summary>
public sealed class LicenseActivationDialogService : ILicenseActivationDialogService
{
    private readonly ILicenseService _licenseService;

    /// <summary>Creates the dialog service for the given license service.</summary>
    public LicenseActivationDialogService(ILicenseService licenseService) =>
        _licenseService = licenseService ?? throw new ArgumentNullException(nameof(licenseService));

    /// <inheritdoc />
    public bool ShowDialog()
    {
        var window = new LicenseActivationWindow(_licenseService);
        if (Application.Current?.MainWindow is { } owner && !ReferenceEquals(owner, window))
        {
            window.Owner = owner;
            window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }

        return window.ShowDialog() == true;
    }
}
