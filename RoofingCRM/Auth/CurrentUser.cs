namespace RoofingCRM.Auth
{
    /// <summary>
    /// The signed-in user, resolved once per request by <see cref="CurrentUserMiddleware"/> and read
    /// by controllers through <c>ApiControllerBase</c>. Never bound from the request body.
    /// </summary>
    public sealed record CurrentUser(
        int UserId,
        string AuthId,
        string Role,
        int? ContractorId,
        string? Email,
        string? DisplayName)
    {
        internal const string ItemKey = nameof(CurrentUser);

        public bool IsContractor => Role == Roles.Contractor;
        public bool IsTeam => Role is Roles.Reviewer or Roles.Admin;
        public bool IsAdmin => Role == Roles.Admin;

        /// <summary>
        /// The @ContractorId to pass to shared procs: the user's company for contractors,
        /// NULL (team view) for Reviewer/Admin.
        /// </summary>
        public int? Scope => IsContractor ? ContractorId : null;

        /// <summary>Contractor's company id. Only call from Contractor-policy endpoints.</summary>
        public int RequiredContractorId => ContractorId
            ?? throw new InvalidOperationException("Endpoint requires a contractor user.");
    }
}
