namespace Repwise.Core.Domain;

/// <summary>
/// Built-in exercise library. Ids are fixed forever: the same exercise has the same id on every device.
/// Never change an existing id; add new exercises with a new literal Guid.
/// </summary>
public static class SeedExercises
{
    public static IReadOnlyList<Exercise> All { get; } =
    [
        Seed("0f1d0e0a-486f-4056-b130-7ccd1c75bfea", "Bench Press", Equipment.Barbell, [T(Muscle.Chest, 1.0m), T(Muscle.Triceps, 0.5m), T(Muscle.FrontDelts, 0.5m)]),
        Seed("f4db2900-db6d-4e63-930d-8a9588644cd2", "Incline Bench Press", Equipment.Barbell, [T(Muscle.Chest, 1.0m), T(Muscle.FrontDelts, 0.5m), T(Muscle.Triceps, 0.5m)]),
        Seed("efaf0c89-6fce-4f50-a394-1a36e1365944", "Dumbbell Bench Press", Equipment.Dumbbell, [T(Muscle.Chest, 1.0m), T(Muscle.Triceps, 0.5m), T(Muscle.FrontDelts, 0.5m)]),
        Seed("6dc65dda-b44f-4eb4-aa58-a15b150ddfe5", "Incline Dumbbell Press", Equipment.Dumbbell, [T(Muscle.Chest, 1.0m), T(Muscle.FrontDelts, 0.5m), T(Muscle.Triceps, 0.5m)]),
        Seed("7ef0773d-4c29-4874-8de6-003917e94239", "Dumbbell Fly", Equipment.Dumbbell, [T(Muscle.Chest, 1.0m)]),
        Seed("f7885957-4f32-468f-9191-66ca0ce99721", "Cable Crossover", Equipment.Cable, [T(Muscle.Chest, 1.0m)]),
        Seed("04113cf3-2106-4160-b1c4-80807c3e04a0", "Chest Press Machine", Equipment.Machine, [T(Muscle.Chest, 1.0m), T(Muscle.Triceps, 0.5m), T(Muscle.FrontDelts, 0.5m)]),
        Seed("61ed41de-d6bc-4f3a-b0fb-ab30cb847508", "Push-Up", Equipment.Bodyweight, [T(Muscle.Chest, 1.0m), T(Muscle.Triceps, 0.5m), T(Muscle.FrontDelts, 0.5m)]),
        Seed("ddfdc904-83a7-4409-9449-1473b87bb26a", "Dip", Equipment.Bodyweight, [T(Muscle.Chest, 1.0m), T(Muscle.Triceps, 0.5m), T(Muscle.FrontDelts, 0.5m)]),
        Seed("480aacee-9ab5-4acc-ab4f-31a202fb3f8a", "Assisted Dip", Equipment.Machine, [T(Muscle.Chest, 1.0m), T(Muscle.Triceps, 0.5m), T(Muscle.FrontDelts, 0.5m)], lowerIsBetter: true),
        Seed("af0afcaa-7d07-4335-a47b-299870cbcabf", "Pull-Up", Equipment.Bodyweight, [T(Muscle.Lats, 1.0m), T(Muscle.Biceps, 0.5m), T(Muscle.UpperBack, 0.5m)]),
        Seed("cd642076-c6f9-44e3-a292-a06f67246afa", "Chin-Up", Equipment.Bodyweight, [T(Muscle.Lats, 1.0m), T(Muscle.Biceps, 0.5m)]),
        Seed("5c9f144a-eb9d-4eb0-beb4-7f0983d3a74f", "Assisted Pull-Up", Equipment.Machine, [T(Muscle.Lats, 1.0m), T(Muscle.Biceps, 0.5m), T(Muscle.UpperBack, 0.5m)], lowerIsBetter: true),
        Seed("0597024b-00a1-49f3-8d1d-aedf087e887b", "Lat Pulldown", Equipment.Cable, [T(Muscle.Lats, 1.0m), T(Muscle.Biceps, 0.5m), T(Muscle.UpperBack, 0.5m)]),
        Seed("6e0f005b-e87a-4a5f-bfad-cb682a2e2892", "Barbell Row", Equipment.Barbell, [T(Muscle.UpperBack, 1.0m), T(Muscle.Lats, 0.5m), T(Muscle.Biceps, 0.5m), T(Muscle.RearDelts, 0.5m)]),
        Seed("e05e53ce-c967-4dda-bf01-b9043bfe4494", "Dumbbell Row", Equipment.Dumbbell, [T(Muscle.Lats, 1.0m), T(Muscle.UpperBack, 0.5m), T(Muscle.Biceps, 0.5m)]),
        Seed("017e231a-f10c-4080-b183-73e2850b7706", "Seated Cable Row", Equipment.Cable, [T(Muscle.UpperBack, 1.0m), T(Muscle.Lats, 0.5m), T(Muscle.Biceps, 0.5m)]),
        Seed("473c2d32-4531-4138-ac32-cd52321d0a9b", "Face Pull", Equipment.Cable, [T(Muscle.RearDelts, 1.0m), T(Muscle.UpperBack, 0.5m)]),
        Seed("3e6172fb-9a7a-45b2-9acc-eb1ed1def623", "Shrug", Equipment.Dumbbell, [T(Muscle.Traps, 1.0m), T(Muscle.Forearms, 0.5m)]),
        Seed("022a4c75-1b62-4886-83c7-61e36bd0d1a9", "Deadlift", Equipment.Barbell, [T(Muscle.LowerBack, 1.0m), T(Muscle.Glutes, 0.5m), T(Muscle.Hamstrings, 0.5m), T(Muscle.Traps, 0.5m), T(Muscle.Forearms, 0.5m)]),
        Seed("0474b4d2-bc98-44f8-8168-478bde73be4e", "Back Extension", Equipment.Bodyweight, [T(Muscle.LowerBack, 1.0m), T(Muscle.Glutes, 0.5m), T(Muscle.Hamstrings, 0.5m)]),
        Seed("4caba955-c547-4d34-b61c-1cbc821937b2", "Overhead Press", Equipment.Barbell, [T(Muscle.FrontDelts, 1.0m), T(Muscle.Triceps, 0.5m), T(Muscle.SideDelts, 0.5m)]),
        Seed("cdfdfab0-caac-4cbc-a521-05f3cf242b0e", "Dumbbell Shoulder Press", Equipment.Dumbbell, [T(Muscle.FrontDelts, 1.0m), T(Muscle.Triceps, 0.5m), T(Muscle.SideDelts, 0.5m)]),
        Seed("d9fcfe80-6e91-441c-80a3-ac0927b47130", "Lateral Raise", Equipment.Dumbbell, [T(Muscle.SideDelts, 1.0m)]),
        Seed("aa31b19e-12f6-4106-8ca6-3613a384fa8c", "Rear Delt Fly", Equipment.Dumbbell, [T(Muscle.RearDelts, 1.0m), T(Muscle.UpperBack, 0.5m)]),
        Seed("846be767-a194-4d04-bd36-00f3f6e72711", "Biceps Curl", Equipment.Dumbbell, [T(Muscle.Biceps, 1.0m), T(Muscle.Forearms, 0.5m)]),
        Seed("31074d80-c04b-4593-85f3-f63ede936a28", "Barbell Curl", Equipment.Barbell, [T(Muscle.Biceps, 1.0m), T(Muscle.Forearms, 0.5m)]),
        Seed("22929475-284d-40d0-96bd-13e4c4b272ea", "Hammer Curl", Equipment.Dumbbell, [T(Muscle.Biceps, 1.0m), T(Muscle.Forearms, 0.5m)]),
        Seed("2ed6c5d7-3509-4506-9c28-fb0f51f085b1", "Triceps Pushdown", Equipment.Cable, [T(Muscle.Triceps, 1.0m)]),
        Seed("adfcb409-f69c-49e7-8543-cf8aa5aa8f1c", "Overhead Triceps Extension", Equipment.Dumbbell, [T(Muscle.Triceps, 1.0m)]),
        Seed("0e11e85a-9f59-4b14-a329-94ff566ee4a4", "Skull Crusher", Equipment.Barbell, [T(Muscle.Triceps, 1.0m)]),
        Seed("a6b0f9ba-510f-4076-ac73-34eee39a006c", "Wrist Curl", Equipment.Dumbbell, [T(Muscle.Forearms, 1.0m)]),
        Seed("ab1ee3fd-dcb6-4a8e-a96d-a9f36ec3b034", "Squat", Equipment.Barbell, [T(Muscle.Quads, 1.0m), T(Muscle.Glutes, 0.5m), T(Muscle.Adductors, 0.5m), T(Muscle.LowerBack, 0.5m)]),
        Seed("3e08b2a1-335b-4dad-85d1-35d8876ac758", "Front Squat", Equipment.Barbell, [T(Muscle.Quads, 1.0m), T(Muscle.Glutes, 0.5m), T(Muscle.Abs, 0.5m)]),
        Seed("9ed4d533-3186-4ad5-a0f7-a8a2a43264ab", "Leg Press", Equipment.Machine, [T(Muscle.Quads, 1.0m), T(Muscle.Glutes, 0.5m), T(Muscle.Adductors, 0.5m)]),
        Seed("fe1957c5-651d-40e6-88af-676df4da4d38", "Bulgarian Split Squat", Equipment.Dumbbell, [T(Muscle.Quads, 1.0m), T(Muscle.Glutes, 0.5m)]),
        Seed("3e9c257c-bc28-447c-9b50-dd1038a8654a", "Leg Extension", Equipment.Machine, [T(Muscle.Quads, 1.0m)]),
        Seed("1479567d-aa47-4983-8175-1016351e0ef2", "Romanian Deadlift", Equipment.Barbell, [T(Muscle.Hamstrings, 1.0m), T(Muscle.Glutes, 0.5m), T(Muscle.LowerBack, 0.5m)]),
        Seed("a16e6caf-393b-4864-9d1e-3def241862f4", "Leg Curl", Equipment.Machine, [T(Muscle.Hamstrings, 1.0m)]),
        Seed("f2d4e416-94f1-4a0c-b96e-7be33b35db01", "Hip Thrust", Equipment.Barbell, [T(Muscle.Glutes, 1.0m), T(Muscle.Hamstrings, 0.5m)]),
        Seed("4a2903fe-5896-4245-ad36-36f2cf337b2b", "Adductor Machine", Equipment.Machine, [T(Muscle.Adductors, 1.0m)]),
        Seed("25001931-58ca-449a-ad6a-386f11927b3d", "Calf Raise", Equipment.Machine, [T(Muscle.Calves, 1.0m)]),
        Seed("56279035-75e6-4fac-aacb-b3102bde0f42", "Plank", Equipment.Bodyweight, [T(Muscle.Abs, 1.0m), T(Muscle.Obliques, 0.5m)]),
        Seed("7e9a6aad-afa1-4f5c-90bd-e37b05c01f92", "Hanging Leg Raise", Equipment.Bodyweight, [T(Muscle.Abs, 1.0m), T(Muscle.Obliques, 0.5m)]),
        Seed("0e2a6820-ffeb-4236-95dd-2329bbd8990b", "Cable Crunch", Equipment.Cable, [T(Muscle.Abs, 1.0m)]),
        Seed("15c96557-26bc-496f-80ef-16b417074da0", "Russian Twist", Equipment.Bodyweight, [T(Muscle.Obliques, 1.0m), T(Muscle.Abs, 0.5m)]),
        // Added with workout plans (2026-12-18). Cable and machine versions are separate because their weights differ.
        Seed("278ad333-a424-43c0-a3a1-4dd42153961e", "Incline Chest Press", Equipment.Machine, [T(Muscle.Chest, 1.0m), T(Muscle.FrontDelts, 0.5m), T(Muscle.Triceps, 0.5m)]),
        Seed("a12dea84-9ac6-4aa3-8b66-524d1084ebc4", "Cable Chest Press", Equipment.Cable, [T(Muscle.Chest, 1.0m), T(Muscle.Triceps, 0.5m), T(Muscle.FrontDelts, 0.5m)]),
        Seed("5889bb75-9fcd-4dc2-97f8-aaac1b5d9790", "Shoulder Press Machine", Equipment.Machine, [T(Muscle.FrontDelts, 1.0m), T(Muscle.Triceps, 0.5m), T(Muscle.SideDelts, 0.5m)]),
        Seed("5bf7efc1-e682-4a1b-8946-0fdae9035378", "Bayesian Curl", Equipment.Cable, [T(Muscle.Biceps, 1.0m)]),
        Seed("a28b9249-37ae-4fdb-80f0-cc797d710507", "Cable Hammer Curl", Equipment.Cable, [T(Muscle.Biceps, 1.0m), T(Muscle.Forearms, 0.5m)]),
        Seed("9c0ec12f-eb0b-4aac-b227-6ac9ff482c50", "Cable Wrist Curl", Equipment.Cable, [T(Muscle.Forearms, 1.0m)]),
        Seed("da3187a6-b61c-48a5-ba3f-3bb72b21f1cd", "Barbell Upright Row", Equipment.Barbell, [T(Muscle.SideDelts, 1.0m), T(Muscle.Traps, 0.5m), T(Muscle.FrontDelts, 0.5m)]),
        Seed("7dc2a574-17ed-407d-b9d5-2b41641d30de", "Overhead Cable Triceps Extension", Equipment.Cable, [T(Muscle.Triceps, 1.0m)]),
    ];

    private static MuscleTarget T(Muscle muscle, decimal factor) => new(muscle, factor);

    private static Exercise Seed(string id, string name, Equipment equipment, MuscleTarget[] targets, bool lowerIsBetter = false) => new()
    {
        Id = Guid.Parse(id),
        Name = name,
        Equipment = equipment,
        Targets = targets,
        LowerIsBetter = lowerIsBetter,
        CreatedAt = DateTimeOffset.UnixEpoch,
        UpdatedAt = DateTimeOffset.UnixEpoch,
    };
}
