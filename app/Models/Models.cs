namespace CriminalId.App.Models;

public class UserInfo
{
    public int Id { get; set; }
    public string Username { get; set; }
    public string Role { get; set; }
    public bool CanEdit => Role == "admin" || Role == "officer";
    public bool IsAdmin => Role == "admin";
}

public class Criminal
{
    public int Id { get; set; }
    public string CaseNo { get; set; }
    public string FullName { get; set; }
    public string Alias { get; set; }
    public string Gender { get; set; } = "Male";
    public DateTime? Dob { get; set; }
    public int? HeightCm { get; set; }
    public string Address { get; set; }
    public string City { get; set; }
    public string State { get; set; }
    public string Status { get; set; } = "Under Investigation";
    public string RiskLevel { get; set; } = "Low";
    public string Notes { get; set; }
    public string PhotoPath { get; set; }
    public int FaceCount { get; set; }
}

public class CrimeRecord
{
    public int Id { get; set; }
    public int CriminalId { get; set; }
    public string FirNo { get; set; }
    public string CrimeType { get; set; }
    public string Description { get; set; }
    public string City { get; set; }
    public string State { get; set; }
    public DateTime? OccurredOn { get; set; }
}

public class SightingRow
{
    public DateTime SeenAt { get; set; }
    public string Name { get; set; }
    public string CaseNo { get; set; }
    public double Similarity { get; set; }
    public string Source { get; set; }
}

public class DashboardData
{
    public int Total, Wanted, InCustody, Faces, Sightings7;
    public List<SightingRow> Recent = new();
    public List<Criminal> Latest = new();
}
