using Microsoft.JSInterop;
using Repwise.Core.Domain;
using Repwise.Core.Storage;

namespace Repwise.Web.Services;

/// <summary>IRecordStore backed by IndexedDB through wwwroot/js/db.js.</summary>
public sealed class IndexedDbRecordStore(IJSRuntime js) : IRecordStore, IAsyncDisposable
{
    private Task<IJSObjectReference>? _module;

    private Task<IJSObjectReference> Module() =>
        _module ??= js.InvokeAsync<IJSObjectReference>("import", "./js/db.js").AsTask();

    public async Task<IReadOnlyList<T>> GetAllAsync<T>(string store) =>
        await (await Module()).InvokeAsync<List<T>>("getAll", store);

    public async Task PutAsync<T>(string store, T record) where T : Entity =>
        await (await Module()).InvokeVoidAsync("put", store, record);

    public async Task PutManyAsync<T>(string store, IReadOnlyList<T> records) where T : Entity =>
        await (await Module()).InvokeVoidAsync("putMany", store, records);

    public async Task ClearAsync(string store) =>
        await (await Module()).InvokeVoidAsync("clear", store);

    public async Task ReplaceAllAsync(IReadOnlyList<Exercise> exercises, IReadOnlyList<Workout> workouts, IReadOnlyList<WorkoutSet> sets, IReadOnlyList<WorkoutPlan> plans, IReadOnlyList<Routine> routines, IReadOnlyList<ExerciseFamily> families, IReadOnlyList<Profile>? profiles = null) =>
        await (await Module()).InvokeVoidAsync("replaceAll", exercises, workouts, sets, plans, routines, families, profiles);

    /// <summary>Asks the browser not to evict stored data.</summary>
    public async Task<bool> RequestPersistAsync() =>
        await (await Module()).InvokeAsync<bool>("requestPersist");

    public async ValueTask DisposeAsync()
    {
        if (_module is not null) await (await _module).DisposeAsync();
    }
}
