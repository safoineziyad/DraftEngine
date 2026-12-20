namespace DraftEngine.App.Services.Licensing;

/// <summary>
/// Shows the modal license activation window and reports whether activation succeeded.
/// </summary>
public interface ILicenseActivationDialogService
{
    /// <summary>Opens the activation window and returns true when a usable license was activated.</summary>
    bool ShowDialog();
}
