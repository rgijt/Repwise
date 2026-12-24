using System.Globalization;
using System.Text.RegularExpressions;
using Repwise.Core.Domain;

namespace Repwise.Core.Storage;

public sealed partial class ProfileRepository(IRecordStore store, TimeProvider time) : IProfileRepository
{
    public const int MaxUsernameLength = 30;
    public const int MinHeightCm = 50;
    public const int MaxHeightCm = 250;

    private readonly SemaphoreSlim _writeLock = new(1, 1);

    private DateOnly Today => DateOnly.FromDateTime(time.GetLocalNow().DateTime);

    public async Task<Profile?> GetAsync() =>
        (await store.GetAllAsync<Profile>(StoreNames.Profile))
            .SingleOrDefault(p => p.Id == Profile.SingleId && p.DeletedAt is null);

    public Task<Profile> SaveDetailsAsync(string? username, string? heightCm, string? email, string? dateOfBirth)
    {
        var errors = new List<string>();
        var name = Blank(username);
        var mail = Blank(email);
        int? height = null;
        DateOnly? birth = null;

        if (name?.Length > MaxUsernameLength)
            errors.Add($"Username can be at most {MaxUsernameLength} characters.");
        if (Blank(heightCm) is { } h)
        {
            if (int.TryParse(h, NumberStyles.None, CultureInfo.InvariantCulture, out var cm) && cm is >= MinHeightCm and <= MaxHeightCm)
                height = cm;
            else
                errors.Add($"Height must be a whole number from {MinHeightCm} to {MaxHeightCm} cm.");
        }
        if (mail is not null && !EmailPattern().IsMatch(mail))
            errors.Add("Email must look like name@example.com.");
        if (Blank(dateOfBirth) is { } d)
        {
            if (!DateOnly.TryParseExact(d, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                errors.Add("Date of birth is not a valid date.");
            else if (date > Today)
                errors.Add("Date of birth can't be in the future.");
            else
                birth = date;
        }
        if (errors.Count > 0) throw new ProfileValidationException(errors);

        return Update(p => p with { Username = name, HeightCm = height, Email = mail, DateOfBirth = birth });
    }

    public Task<Profile> SavePictureAsync(string? pictureDataUrl) =>
        Update(p => p with { PictureDataUrl = pictureDataUrl });

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    // Read and write under one lock, so a picture and the details saved at the same time don't undo each other.
    private async Task<Profile> Update(Func<Profile, Profile> change)
    {
        await _writeLock.WaitAsync();
        try
        {
            var now = time.GetUtcNow();
            var current = await GetAsync() ?? new Profile { Id = Profile.SingleId, CreatedAt = now };
            var saved = change(current) with { UpdatedAt = now };
            await store.PutAsync(StoreNames.Profile, saved);
            return saved;
        }
        finally
        {
            _writeLock.Release();
        }
    }

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex EmailPattern();
}
