using RoofingCRM.DTO.Responses.Invites;

namespace RoofingCRM.Services.Invites
{
    public enum InviteOutcome
    {
        Sent,
        /// <summary>Auth0 Management settings are missing; nothing was created.</summary>
        NotConfigured,
        /// <summary>The contractor company does not exist or is inactive.</summary>
        InvalidContractor,
        AlreadyExists,
        UserNotFound,
        /// <summary>Auth0 rejected the call. Details are in the log, not the response.</summary>
        ProviderFailed,
    }

    public class InviteResult
    {
        public InviteOutcome Outcome { get; init; }
        public InviteResponseDTO? Response { get; init; }
        public string? Detail { get; init; }

        public static InviteResult Sent(InviteResponseDTO response) => new() { Outcome = InviteOutcome.Sent, Response = response };

        public static InviteResult Fail(InviteOutcome outcome, string? detail = null) => new() { Outcome = outcome, Detail = detail };
    }
}
