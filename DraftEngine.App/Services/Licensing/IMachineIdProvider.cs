namespace DraftEngine.App.Services.Licensing;

/// <summary>Provides the current Windows installation identifier for optional license binding.</summary>
public interface IMachineIdProvider
{
    string CurrentMachineId { get; }
}
