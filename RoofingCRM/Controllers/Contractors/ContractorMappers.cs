using RoofingCRM.DataLayer.Entities.Contractors;
using RoofingCRM.DTO.Responses.Contractors;

namespace RoofingCRM.Controllers.Contractors
{
    public static class ContractorMappers
    {
        public static ContractorResponseDTO ToResponseDTO(this Contractor e) => new()
        {
            ContractorId = e.ContractorId,
            Name = e.Name,
            Email = e.Email,
            Phone = e.Phone,
            IsActive = e.IsActive,
            CreatedAt = e.CreatedAt,
            AccountManagerUserId = e.AccountManagerUserId,
            AccountManagerName = e.AccountManagerName,
            UserCount = e.UserCount,
            ClaimCount = e.ClaimCount,
        };
    }
}
