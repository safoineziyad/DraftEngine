namespace DraftEngine.App.Services.Privacy;

/// <summary>
/// Shows the modal "delete all local data" confirmation that requires the user to type
/// DELETE before the action can run.
/// </summary>
public interface IDeleteAllDataDialogService
{
    /// <summary>Returns true only when the user typed DELETE and confirmed.</summary>
    bool ShowDialog();
}
