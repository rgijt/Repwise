namespace Repwise.Core.Domain;

/// <summary>The one user of this phone. Every field is optional.</summary>
public sealed record Profile : Entity
{
    /// <summary>There is only ever one profile, so it always has this id.</summary>
    public static readonly Guid SingleId = new("5b0f6c1e-9d0a-4f57-8a53-2f1b7a3c9e10");

    public string? Username { get; init; }
    public int? HeightCm { get; init; }
    public string? Email { get; init; }
    public DateOnly? DateOfBirth { get; init; }
    /// <summary>Square JPEG as a data URL.</summary>
    public string? PictureDataUrl { get; init; }
}
