namespace RoofingCRM.DataLayer
{
    /// <summary>
    /// What the caller may see. Every repository method a signed-in user can reach takes one, and it
    /// becomes the procs' @ContractorId and @TeamScopeUserId parameters (see the SCOPING section of
    /// dbo.RoofingClaims_Schema.sql). Built only from the token by <see cref="Auth.CurrentUser.Access"/>,
    /// never from the request.
    /// <list type="bullet">
    ///   <item>Contractor: <see cref="ContractorId"/> = their company. Only that company's claims.</item>
    ///   <item>Reviewer: <see cref="TeamScopeUserId"/> = their UserId. Only the companies they manage.</item>
    ///   <item>Admin, and system work such as notifications: <see cref="Unrestricted"/>.</item>
    /// </list>
    /// </summary>
    public readonly record struct AccessScope(int? ContractorId, int? TeamScopeUserId)
    {
        /// <summary>No restriction: admins, and background work that is not acting for a user.</summary>
        public static AccessScope Unrestricted => default;

        public static AccessScope ForContractor(int contractorId) => new(contractorId, null);

        public static AccessScope ForReviewer(int userId) => new(null, userId);

        public bool IsContractor => ContractorId is not null;
    }
}
