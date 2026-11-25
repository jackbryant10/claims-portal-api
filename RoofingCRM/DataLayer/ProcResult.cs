namespace RoofingCRM.DataLayer
{
    /// <summary>
    /// Stored procedure return codes. Every proc reports its outcome through RETURN
    /// (see the header of SQL/Tables/dbo.RoofingClaims_Schema.sql). Kept in sync with the SQL.
    /// </summary>
    public enum ProcResult
    {
        Ok = 0,
        NotFound = 1,          // or not visible to the caller
        InvalidState = 2,      // wrong claim status for this action
        ValidationFailed = 3,
    }
}
