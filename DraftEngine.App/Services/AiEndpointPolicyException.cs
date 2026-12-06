using System.Net.Http;

namespace DraftEngine.App.Services;

public enum AiEndpointPolicyFailure
{
    Disabled,
    ConsentRequired,
    InvalidDestination,
    NonLoopbackDestination,
    RedirectRejected,
}

public sealed class AiEndpointPolicyException : HttpRequestException
{
    public AiEndpointPolicyException(AiEndpointPolicyFailure failure)
        : base("The AI request was blocked by the configured data-handling policy.")
    {
        Failure = failure;
    }

    public AiEndpointPolicyFailure Failure { get; }
}
