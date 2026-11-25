namespace RoofingCRM.DTO
{
    /// <summary>
    /// Error texts for the DTO validation attributes, so every endpoint words them the same way.
    /// {1} and {2} are the attribute's limits.
    /// <para>
    /// Lengths must be checked here: SQL silently truncates an oversized NVARCHAR parameter.
    /// Business rules (status, ownership) stay in the procs.
    /// </para>
    /// </summary>
    public static class ValidationMessages
    {
        public const string Required = "Required.";
        public const string MaxLength = "Must be {1} characters or fewer.";
        public const string Range = "Must be between {1} and {2}.";

        /// <summary>DECIMAL(12,2).</summary>
        public const string MaxMoney = "9999999999.99";
        public const string MinQty = "-9999999999.99";
    }
}
