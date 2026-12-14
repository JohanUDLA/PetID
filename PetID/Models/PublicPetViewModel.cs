namespace PetID.Models;

public class PublicPetViewModel
{
    public bool IsAvailable { get; set; }
    public string? PetName { get; set; }
    public string? Species { get; set; }
    public string? Breed { get; set; }
    public string? Description { get; set; }
    public string? PhotoPath { get; set; }
    public string? PublicContact { get; set; }
    public bool IsLost { get; set; }
}
