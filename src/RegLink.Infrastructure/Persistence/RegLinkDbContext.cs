using Microsoft.EntityFrameworkCore;
using RegLink.Domain.Entities;

namespace RegLink.Infrastructure.Persistence;

public sealed class RegLinkDbContext(DbContextOptions<RegLinkDbContext> options) : DbContext(options)
{
    public DbSet<AdminUser> AdminUsers => Set<AdminUser>();
    public DbSet<Tournament> Tournaments => Set<Tournament>();
    public DbSet<RegistrationLink> RegistrationLinks => Set<RegistrationLink>();
    public DbSet<Registration> Registrations => Set<Registration>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<Auction> Auctions => Set<Auction>();
    public DbSet<AuctionTeam> AuctionTeams => Set<AuctionTeam>();
    public DbSet<AuctionLot> AuctionLots => Set<AuctionLot>();
    public DbSet<CricketMatch> Matches => Set<CricketMatch>();
    public DbSet<MatchInnings> MatchInnings => Set<MatchInnings>();
    public DbSet<BallEvent> BallEvents => Set<BallEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(RegLinkDbContext).Assembly);
    }
}
