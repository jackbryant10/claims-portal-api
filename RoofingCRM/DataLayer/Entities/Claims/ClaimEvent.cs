namespace RoofingCRM.DataLayer.Entities.Claims
{
    /// <summary>A history entry (fourth result set of dbo.ClaimGetById).</summary>
    public class ClaimEvent
    {
        public long ClaimEventId { get; set; }
        public string EventType { get; set; } = "";
        public byte? FromStatusId { get; set; }
        public byte? ToStatusId { get; set; }
        public string? Message { get; set; }
        public bool IsInternal { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? ActorName { get; set; }
    }
}
