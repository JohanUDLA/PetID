namespace PetID.Models;

public class NfcScanEvent
{
    public long Id { get; set; }
    public int NfcIdentifierId { get; set; }
    public DateTime ScannedAt { get; set; }

    public NfcIdentifier NfcIdentifier { get; set; } = null!;
}
