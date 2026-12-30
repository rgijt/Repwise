using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Repwise.Core.Backup;
using Repwise.Core.Storage;
using Repwise.Web.Services;
using Repwise.Tests.Support;

namespace Repwise.Tests.Web;

/// <summary>bUnit context with the real repositories over an in-memory store, seeded.</summary>
public abstract class AppTestContext : BunitContext
{
    protected readonly GatedRecordStore Store = new(new InMemoryRecordStore());
    protected readonly FakeTimeProvider Time = new(new DateTimeOffset(2026, 12, 18, 17, 0, 0, TimeSpan.Zero));
    protected readonly ExerciseRepository Exercises;
    protected readonly WorkoutRepository Workouts;
    protected readonly PlanRepository Plans;
    protected readonly RoutineRepository Routines;
    protected readonly ExerciseFamilyRepository Families;

    protected readonly ProfileRepository Profiles;

    protected AppTestContext()
    {
        Exercises = new ExerciseRepository(Store, Time);
        Workouts = new WorkoutRepository(Store, Time);
        Plans = new PlanRepository(Store, Time);
        Routines = new RoutineRepository(Store, Time);
        Families = new ExerciseFamilyRepository(Store, Time);
        Profiles = new ProfileRepository(Store, Time);
        Services.AddSingleton<TimeProvider>(Time);
        Services.AddSingleton<IRecordStore>(Store);
        Services.AddSingleton<IExerciseRepository>(Exercises);
        Services.AddSingleton<IWorkoutRepository>(Workouts);
        Services.AddSingleton<IPlanRepository>(Plans);
        Services.AddSingleton<IRoutineRepository>(Routines);
        Services.AddSingleton<IExerciseFamilyRepository>(Families);
        Services.AddSingleton<IProfileRepository>(Profiles);
        Services.AddSingleton(new BackupService(Store, Time));
        Services.AddSingleton<FileDownloader>();
        Services.AddSingleton<ClockSetting>();
        JSInterop.Mode = JSRuntimeMode.Loose;
        new ExerciseCatalog(Store, Time).EnsureAsync().GetAwaiter().GetResult();
    }

    protected Guid ExerciseId(string name) =>
        Exercises.GetAllAsync().GetAwaiter().GetResult().Single(e => e.Name == name).Id;
}
