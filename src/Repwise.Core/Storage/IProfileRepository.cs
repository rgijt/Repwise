using Repwise.Core.Domain;

namespace Repwise.Core.Storage;

public interface IProfileRepository
{
    /// <summary>Null when nothing was saved yet.</summary>
    Task<Profile?> GetAsync();
    /// <summary>
    /// Saves the text fields and keeps the picture. Blank means empty. Throws
    /// <see cref="ProfileValidationException"/>, saving nothing, when a field is invalid.
    /// </summary>
    Task<Profile> SaveDetailsAsync(string? username, string? heightCm, string? email, string? dateOfBirth);
    /// <summary>Saves or (with null) removes the picture and keeps the text fields.</summary>
    Task<Profile> SavePictureAsync(string? pictureDataUrl);
}
