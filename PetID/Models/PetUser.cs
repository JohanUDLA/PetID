namespace PetID.Models;

public class PetUser
{
    public int Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string NormalizedEmail { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;

    public ICollection<PetProfile> Pets { get; set; } = new List<PetProfile>();
    public ICollection<NfcIdentifier> NfcIdentifiers { get; set; } = new List<NfcIdentifier>();
}
