using Microsoft.Extensions.Time.Testing;
using Repwise.Core.Domain;
using Repwise.Core.Storage;
using Repwise.Tests.Support;

namespace Repwise.Tests.Storage;

public class ProfileRepositoryTests
{
    private readonly GatedRecordStore _store = new(new InMemoryRecordStore());
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 18, 17, 0, 0, TimeSpan.Zero));
    private readonly ProfileRepository _profiles;

    public ProfileRepositoryTests() => _profiles = new(_store, _time);

    [Fact]
    public async Task NothingSaved_IsNull() => Assert.Null(await _profiles.GetAsync());

    [Fact]
    public async Task SaveDetails_TrimsAndStores_UnderOneId()
    {
        await _profiles.SaveDetailsAsync(" Sam ", " 182 ", " sam@example.com ", "1990-05-14");
        _time.Advance(TimeSpan.FromDays(1));
        await _profiles.SaveDetailsAsync("", "182", "sam@example.com", "1990-05-14");

        var p = Assert.Single(await _store.GetAllAsync<Profile>(StoreNames.Profile));
        Assert.Equal(Profile.SingleId, p.Id);
        Assert.Null(p.Username);
        Assert.Equal(182, p.HeightCm);
        Assert.Equal("sam@example.com", p.Email);
        Assert.Equal(new DateOnly(1990, 5, 14), p.DateOfBirth);
        Assert.Equal(TimeSpan.FromDays(1), p.UpdatedAt - p.CreatedAt);
    }

    [Fact]
    public async Task SaveDetails_AllBlank_IsAllowed()
    {
        var p = await _profiles.SaveDetailsAsync(null, " ", "", null);

        Assert.Null(p.Username);
        Assert.Null(p.HeightCm);
        Assert.Null(p.Email);
        Assert.Null(p.DateOfBirth);
    }

    [Theory]
    [InlineData("50", "2026-12-18")]
    [InlineData("250", "1900-01-01")]
    public async Task SaveDetails_Limits_AreAllowed(string height, string birth)
    {
        var p = await _profiles.SaveDetailsAsync(new string('a', 30), height, "a@b.nl", birth);

        Assert.Equal(int.Parse(height), p.HeightCm);
    }

    [Theory]
    [InlineData("abcdefghijabcdefghijabcdefghijk", "", "", "", "Username")]
    [InlineData("", "49", "", "", "Height")]
    [InlineData("", "251", "", "", "Height")]
    [InlineData("", "182.5", "", "", "Height")]
    [InlineData("", "-182", "", "", "Height")]
    [InlineData("", "tall", "", "", "Height")]
    [InlineData("", "", "sam@", "", "Email")]
    [InlineData("", "", "sam", "", "Email")]
    [InlineData("", "", "s am@example.com", "", "Email")]
    [InlineData("", "", "", "2026-12-19", "Date of birth")]
    [InlineData("", "", "", "14/05/1990", "Date of birth")]
    public async Task SaveDetails_Invalid_NamesTheField_AndSavesNothing(string name, string height, string email, string birth, string field)
    {
        var e = await Assert.ThrowsAsync<ProfileValidationException>(() => _profiles.SaveDetailsAsync(name, height, email, birth));

        Assert.StartsWith(field, Assert.Single(e.Errors));
        Assert.Null(await _profiles.GetAsync());
    }

    [Fact]
    public async Task DateOfBirth_Today_FollowsTheLocalDate()
    {
        _time.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("plus10", TimeSpan.FromHours(10), "plus10", "plus10"));

        var p = await _profiles.SaveDetailsAsync("", "", "", "2026-12-19");

        Assert.Equal(new DateOnly(2026, 12, 19), p.DateOfBirth);
    }

    [Fact]
    public async Task PictureAndDetails_KeepEachOther_EvenWhenSavedAtOnce()
    {
        _store.Hold();
        var picture = _profiles.SavePictureAsync("data:image/jpeg;base64,AAAA");
        var details = _profiles.SaveDetailsAsync("Sam", "", "", "");
        _store.Release();
        await Task.WhenAll(picture, details);

        var p = (await _profiles.GetAsync())!;
        Assert.Equal("Sam", p.Username);
        Assert.Equal("data:image/jpeg;base64,AAAA", p.PictureDataUrl);

        await _profiles.SavePictureAsync(null);
        Assert.Null((await _profiles.GetAsync())!.PictureDataUrl);
        Assert.Equal("Sam", (await _profiles.GetAsync())!.Username);
    }
}
