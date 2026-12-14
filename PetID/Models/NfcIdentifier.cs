namespace PetID.Models;

public class NfcIdentifier
{
    public int Id { get; set; }
    public int OwnerId { get; set; }
    public int? PetId { get; set; }
    public Guid PublicId { get; set; }
    public string? NfcUid { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }

    public PetUser Owner { get; set; } = null!;
    public PetProfile? Pet { get; set; }
}
