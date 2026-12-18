using System.Text.Json.Serialization;

namespace Repwise.Core.Domain;

public sealed record Workout : Entity
{
    public DateTimeOffset StartedAt { get; init; }
    public DateTimeOffset? EndedAt { get; init; }
    public string? Notes { get; init; }

    [JsonIgnore]
    public bool IsActive => EndedAt is null;
}
