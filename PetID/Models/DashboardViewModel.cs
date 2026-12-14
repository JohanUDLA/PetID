namespace PetID.Models;

public class DashboardViewModel
{
    public int PetsCount { get; set; }
    public int ActiveNfcCount { get; set; }
    public int ScansThisMonth { get; set; }
    public int PendingAlerts { get; set; }
    public int UnassignedNfcCount { get; set; }
    public int DisabledNfcCount { get; set; }
    public List<NfcDashboardItem> Identifiers { get; set; } = new();
    public List<ScanMonthStat> ScansByMonth { get; set; } = new();
    public List<SpeciesStat> PetsBySpecies { get; set; } = new();
    public List<RecentScanItem> RecentScans { get; set; } = new();
}

public class NfcDashboardItem
{
    public int Id { get; set; }
    public Guid PublicId { get; set; }
    public string? NfcUid { get; set; }
    public string? PetName { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastActivity { get; set; }
}

public class ScanMonthStat
{
    public string Label { get; set; } = string.Empty;
    public int Count { get; set; }
}

public class SpeciesStat
{
    public string Species { get; set; } = string.Empty;
    public int Count { get; set; }
    public int Percent { get; set; }
}

public class RecentScanItem
{
    public string PetName { get; set; } = string.Empty;
    public DateTime ScannedAt { get; set; }
}
