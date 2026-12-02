namespace RoofingCRM.DataLayer.Repository
{
    public static class Constants
    {
        public const string SQLConnectionConfigurationKey = "SqlServer";
        public const int SQLCommandTimeOut = 30;

        // ----- AppUser -----
        public const string AppUserUpsert = "dbo.AppUserUpsert";
        public const string AppUserGetTeam = "dbo.AppUserGetTeam";

        // ----- Claim -----
        public const string ClaimGetListForContractor = "dbo.ClaimGetListForContractor";
        public const string ClaimGetListForTeam = "dbo.ClaimGetListForTeam";
        public const string ClaimGetById = "dbo.ClaimGetById";
        public const string ClaimCreate = "dbo.ClaimCreate";
        public const string ClaimUpdateDetails = "dbo.ClaimUpdateDetails";
        public const string ClaimSubmit = "dbo.ClaimSubmit";
        public const string ClaimProvideInfo = "dbo.ClaimProvideInfo";
        public const string ClaimDeleteDraft = "dbo.ClaimDeleteDraft";
        public const string ClaimAssign = "dbo.ClaimAssign";
        public const string ClaimRequestInfo = "dbo.ClaimRequestInfo";
        public const string ClaimSendFindings = "dbo.ClaimSendFindings";
        public const string ClaimEventCreate = "dbo.ClaimEventCreate";

        // ----- ClaimFile -----
        public const string ClaimFileCreate = "dbo.ClaimFileCreate";
        public const string ClaimFileGetById = "dbo.ClaimFileGetById";
        public const string ClaimFileMarkUploaded = "dbo.ClaimFileMarkUploaded";
        public const string ClaimFileDelete = "dbo.ClaimFileDelete";

        // ----- ClaimLink -----
        public const string ClaimLinkCreate = "dbo.ClaimLinkCreate";
        public const string ClaimLinkDelete = "dbo.ClaimLinkDelete";

        // ----- Finding -----
        public const string FindingCreate = "dbo.FindingCreate";
        public const string FindingUpdate = "dbo.FindingUpdate";
        public const string FindingDelete = "dbo.FindingDelete";

        // ----- Contractor -----
        public const string ContractorGetAll = "dbo.ContractorGetAll";
        public const string ContractorGetById = "dbo.ContractorGetById";
        public const string ContractorCreate = "dbo.ContractorCreate";
        public const string ContractorUpdate = "dbo.ContractorUpdate";
        public const string ContractorSetAccountManager = "dbo.ContractorSetAccountManager";

        // ----- Invitation -----
        public const string InvitationCreate = "dbo.InvitationCreate";
        public const string InvitationGetOpen = "dbo.InvitationGetOpen";
        public const string InvitationGetById = "dbo.InvitationGetById";
        public const string InvitationGetUsableByToken = "dbo.InvitationGetUsableByToken";
        public const string InvitationRefresh = "dbo.InvitationRefresh";
        public const string InvitationRevoke = "dbo.InvitationRevoke";
        public const string InvitationClaim = "dbo.InvitationClaim";
        public const string InvitationRelease = "dbo.InvitationRelease";
    }
}
