namespace Repwise.Core.Domain;

/// <summary>Base for all stored records. Sync-ready: client ids, timestamps, soft delete.</summary>
public abstract record Entity
{
    public required Guid Id { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
    public DateTimeOffset? DeletedAt { get; init; }
}
