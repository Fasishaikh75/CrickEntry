namespace RegLink.Domain.Entities;

public class Tournament
{
    public int TournamentId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int EditionNumber { get; set; } = 1;
    public string Venue { get; set; } = string.Empty;
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public string? LogoPath { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    public ICollection<RegistrationLink> RegistrationLinks { get; set; } = new List<RegistrationLink>();
}
