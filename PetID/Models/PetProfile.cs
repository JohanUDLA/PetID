namespace PetID.Models;

public class PetProfile
{
    public int Id { get; set; }
    public int OwnerId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Species { get; set; } = string.Empty;
    public string? Breed { get; set; }
    public string? Description { get; set; }
    public string? PhotoPath { get; set; }
    public string? PublicContact { get; set; }
    public bool IsLost { get; set; }
    public DateTime CreatedAt { get; set; }

    public PetUser Owner { get; set; } = null!;
    public ICollection<NfcIdentifier> NfcIdentifiers { get; set; } = new List<NfcIdentifier>();
}
