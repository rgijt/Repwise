using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Repwise.Core.Backup;
using Repwise.Core.Storage;
using Repwise.Web;
using Repwise.Web.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IndexedDbRecordStore>();
builder.Services.AddSingleton<IRecordStore>(sp => sp.GetRequiredService<IndexedDbRecordStore>());
builder.Services.AddSingleton<IExerciseRepository, ExerciseRepository>();
builder.Services.AddSingleton<IWorkoutRepository, WorkoutRepository>();
builder.Services.AddSingleton<IPlanRepository, PlanRepository>();
builder.Services.AddSingleton<IRoutineRepository, RoutineRepository>();
builder.Services.AddSingleton<IExerciseFamilyRepository, ExerciseFamilyRepository>();
builder.Services.AddSingleton<IProfileRepository, ProfileRepository>();
builder.Services.AddSingleton<ExerciseCatalog>();
builder.Services.AddSingleton<BackupService>();
builder.Services.AddSingleton<FileDownloader>();
builder.Services.AddSingleton<ClockSetting>();

var host = builder.Build();

await host.Services.GetRequiredService<IndexedDbRecordStore>().RequestPersistAsync();
await host.Services.GetRequiredService<ExerciseCatalog>().EnsureAsync();

await host.RunAsync();
