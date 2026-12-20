using Microsoft.Extensions.Time.Testing;
using Repwise.Core.Domain;
using Repwise.Core.Storage;
using Repwise.Tests.Support;

namespace Repwise.Tests.Storage;

public class ExerciseRepositoryTests
{
    private readonly InMemoryRecordStore _store = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 18, 10, 0, 0, TimeSpan.Zero));
    private ExerciseRepository Repo => new(_store, _time);

    [Fact]
    public async Task Save_SetsTimestamps()
    {
        var now = _time.GetUtcNow();
        var saved = await Repo.SaveAsync(new Exercise { Id = Guid.NewGuid(), Name = "Custom" });
        Assert.Equal(now, saved.CreatedAt);
        Assert.Equal(now, saved.UpdatedAt);

        _time.Advance(TimeSpan.FromMinutes(1));
        var again = await Repo.SaveAsync(saved with { Name = "Renamed" });

        Assert.Equal(now, again.CreatedAt);
        Assert.Equal(now.AddMinutes(1), again.UpdatedAt);
    }

    [Fact]
    public async Task GetAll_HidesArchivedUnlessRequested_AndHidesDeleted()
    {
        await Repo.SaveAsync(new Exercise { Id = Guid.NewGuid(), Name = "Active" });
        await Repo.SaveAsync(new Exercise { Id = Guid.NewGuid(), Name = "Archived", IsArchived = true });
        await Repo.SaveAsync(new Exercise { Id = Guid.NewGuid(), Name = "Deleted", DeletedAt = _time.GetUtcNow() });

        Assert.Equal(["Active"], (await Repo.GetAllAsync()).Select(e => e.Name));
        Assert.Equal(["Active", "Archived"], (await Repo.GetAllAsync(includeArchived: true)).Select(e => e.Name));
    }
}
