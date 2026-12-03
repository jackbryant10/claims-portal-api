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
        /// What this user may see, for every repository call made on their behalf: their company for
        /// contractors, the companies they manage for reviewers, everything for admins. An unknown
        /// role throws rather than falling back to the unrestricted view.
        /// </summary>
        public DataLayer.AccessScope Access => Role switch
        {
            Roles.Contractor => DataLayer.AccessScope.ForContractor(RequiredContractorId),
            Roles.Reviewer => DataLayer.AccessScope.ForReviewer(UserId),
            Roles.Admin => DataLayer.AccessScope.Unrestricted,
            _ => throw new InvalidOperationException($"No access scope for role '{Role}'."),
        };

        /// <summary>Contractor's company id. Only call from Contractor-policy endpoints.</summary>
        public int RequiredContractorId => ContractorId
            ?? throw new InvalidOperationException("Endpoint requires a contractor user.");
    }
}
