namespace RoofingCRM.Services.Invites
{
    /// <summary>How an invite operation ended. The controller maps each to an HTTP status.</summary>
    public enum InviteOutcome
    {
        Ok,
        /// <summary>404: unknown, out of scope, expired, used or revoked. Never says which.</summary>
        NotFound,
        /// <summary>403: the caller may not do this (e.g. a reviewer inviting a team member, wrong email).</summary>
        Forbidden,
        /// <summary>409: the email already has an account or an open invite; the user is already set up.</summary>
        Conflict,
        /// <summary>400: e.g. the account manager is not an active team member.</summary>
        Invalid,
        /// <summary>503: Auth0 Management settings are missing.</summary>
        NotConfigured,
        /// <summary>502: the identity provider rejected the call. Details are in the log.</summary>
        ProviderFailed,
    }

    public sealed class InviteResult<T>
    {
        public InviteOutcome Outcome { get; init; }
        public T? Value { get; init; }
        public string? Detail { get; init; }

        public bool IsOk => Outcome == InviteOutcome.Ok;

        public static InviteResult<T> Ok(T value) => new() { Outcome = InviteOutcome.Ok, Value = value };

        public static InviteResult<T> Fail(InviteOutcome outcome, string detail) => new() { Outcome = outcome, Detail = detail };
    }
}
