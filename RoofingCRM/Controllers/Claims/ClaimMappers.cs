using RoofingCRM.DataLayer.Entities.Claims;
using RoofingCRM.DTO.Requests.Claims;
using RoofingCRM.DTO.Responses.Claims;

namespace RoofingCRM.Controllers.Claims
{
    public static class ClaimMappers
    {
        public static ContractorClaimResponseDTO ToResponseDTO(this ContractorClaimListItem e) => new()
        {
            ClaimId = e.ClaimId,
            HomeownerName = e.HomeownerName,
            ClaimNumber = e.ClaimNumber,
            InsuranceCarrier = e.InsuranceCarrier,
            StatusId = e.StatusId,
            StatusCode = e.StatusCode,
            StatusName = e.StatusName,
            CreatedAt = e.CreatedAt,
            SubmittedAt = e.SubmittedAt,
            FindingsSentAt = e.FindingsSentAt,
            LastUpdatedAt = e.LastUpdatedAt,
            SubmittedByName = e.SubmittedByName,
            TotalSavings = e.TotalSavings,
        };

        public static TeamClaimResponseDTO ToResponseDTO(this TeamClaimListItem e) => new()
        {
            ClaimId = e.ClaimId,
            ContractorId = e.ContractorId,
            ContractorName = e.ContractorName,
            HomeownerName = e.HomeownerName,
            ClaimNumber = e.ClaimNumber,
            InsuranceCarrier = e.InsuranceCarrier,
            StatusId = e.StatusId,
            StatusCode = e.StatusCode,
            StatusName = e.StatusName,
            AssignedToUserId = e.AssignedToUserId,
            AssignedToName = e.AssignedToName,
            SubmittedAt = e.SubmittedAt,
            LastUpdatedAt = e.LastUpdatedAt,
            PhotoCount = e.PhotoCount,
            FindingCount = e.FindingCount,
            TotalSavings = e.TotalSavings,
        };

        public static ClaimDetailResponseDTO ToResponseDTO(this ClaimDetail e) => new()
        {
            Claim = e.Claim.ToResponseDTO(),
            Files = e.Files.Select(ToResponseDTO).ToList(),
            Findings = e.Findings.Select(ToResponseDTO).ToList(),
            Events = e.Events.Select(ToResponseDTO).ToList(),
            Links = e.Links.Select(ToResponseDTO).ToList(),
        };

        public static ClaimLinkResponseDTO ToResponseDTO(this ClaimLinkItem e) => new()
        {
            ClaimLinkId = e.ClaimLinkId,
            Url = e.Url,
            Label = e.Label,
            CreatedAt = e.CreatedAt,
            AddedByName = e.AddedByName,
        };

        public static ClaimHeaderResponseDTO ToResponseDTO(this ClaimHeader e) => new()
        {
            ClaimId = e.ClaimId,
            ContractorId = e.ContractorId,
            ContractorName = e.ContractorName,
            HomeownerName = e.HomeownerName,
            ClaimNumber = e.ClaimNumber,
            InsuranceCarrier = e.InsuranceCarrier,
            PropertyAddress = e.PropertyAddress,
            StatusId = e.StatusId,
            StatusCode = e.StatusCode,
            StatusName = e.StatusName,
            SubmittedByUserId = e.SubmittedByUserId,
            SubmittedByName = e.SubmittedByName,
            AssignedToUserId = e.AssignedToUserId,
            AssignedToName = e.AssignedToName,
            CreatedAt = e.CreatedAt,
            SubmittedAt = e.SubmittedAt,
            FindingsSentAt = e.FindingsSentAt,
            LastUpdatedAt = e.LastUpdatedAt,
            TotalSavings = e.TotalSavings,
        };

        public static ClaimFileResponseDTO ToResponseDTO(this ClaimFileItem e) => new()
        {
            ClaimFileId = e.ClaimFileId,
            FileTypeId = e.FileTypeId,
            FileTypeCode = e.FileTypeCode,
            OriginalFileName = e.OriginalFileName,
            ContentType = e.ContentType,
            SizeBytes = e.SizeBytes,
            UploadedAt = e.UploadedAt,
            UploadedByName = e.UploadedByName,
        };

        public static FindingResponseDTO ToResponseDTO(this Finding e) => new()
        {
            FindingId = e.FindingId,
            Description = e.Description,
            Amount = e.Amount,
            ItemType = e.ItemType,
            ExistingQty = e.ExistingQty,
            CorrectedQty = e.CorrectedQty,
            Unit = e.Unit,
            UnitPrice = e.UnitPrice,
            Priority = e.Priority,
            Evidence = e.Evidence,
            VerifyNote = e.VerifyNote,
            Source = e.Source,
            SortOrder = e.SortOrder,
            CreatedAt = e.CreatedAt,
            CreatedByName = e.CreatedByName,
        };

        public static ClaimEventResponseDTO ToResponseDTO(this ClaimEvent e) => new()
        {
            ClaimEventId = e.ClaimEventId,
            EventType = e.EventType,
            FromStatusId = e.FromStatusId,
            ToStatusId = e.ToStatusId,
            Message = e.Message,
            IsInternal = e.IsInternal,
            CreatedAt = e.CreatedAt,
            ActorName = e.ActorName,
        };

        /// <summary>Item types are stored lower-case.</summary>
        public static FindingFields ToFindingFields(this FindingRequestDTO r) => new()
        {
            Description = r.Description,
            Amount = r.Amount,
            ItemType = r.ItemType?.ToLowerInvariant(),
            ExistingQty = r.ExistingQty,
            CorrectedQty = r.CorrectedQty,
            Unit = r.Unit,
            UnitPrice = r.UnitPrice,
            Priority = r.Priority,
            Evidence = r.Evidence,
            VerifyNote = r.VerifyNote,
        };
    }
}
