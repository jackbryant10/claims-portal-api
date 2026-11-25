namespace RoofingCRM.DTO.Responses
{
    /// <summary>Body of a 201 for anything identified by an int id.</summary>
    public class CreatedIdResponseDTO(int id)
    {
        public int Id { get; set; } = id;
    }
}
