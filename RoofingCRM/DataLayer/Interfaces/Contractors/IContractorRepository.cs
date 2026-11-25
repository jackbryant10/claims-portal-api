using RoofingCRM.DataLayer.Entities.Contractors;

namespace RoofingCRM.DataLayer.Interfaces.Contractors
{
    public interface IContractorRepository
    {
        Task<List<Contractor>> GetAllAsync(bool includeInactive, CancellationToken token);
        Task<Contractor?> GetByIdAsync(int contractorId, CancellationToken token);
        Task<(ProcResult Result, int ContractorId)> CreateAsync(string name, string? email, string? phone, CancellationToken token);
        Task<ProcResult> UpdateAsync(int contractorId, string name, string? email, string? phone, bool isActive, CancellationToken token);
    }
}
