using System.Text.Json;
using Microsoft.Extensions.Logging;
using RegLink.Application.Services;
using RegLink.Domain.Entities;
using RegLink.Domain.Helpers;
using RegLink.Infrastructure.Persistence;

namespace RegLink.Infrastructure.Security;

public sealed class AuditService(RegLinkDbContext db, ILogger<AuditService> logger) : IAuditService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    public async Task LogAsync(
        string action,
        string entityType,
        string? entityId,
        object? details,
        int? adminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        var detailsJson = details is null ? null : JsonSerializer.Serialize(details, JsonOptions);

        db.AuditLogs.Add(new AuditLog
        {
            AtUtc = IstTime.UtcNow,
            AdminId = adminId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            DetailsJson = detailsJson,
            IpHash = ipHash
        });

        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Audit {Action} {EntityType} {EntityId} by AdminId={AdminId}",
            action,
            entityType,
            entityId,
            adminId);
    }
}
