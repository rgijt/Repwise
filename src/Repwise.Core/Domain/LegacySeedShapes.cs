namespace Repwise.Core.Domain;

/// <summary>Equipment and "lower is better" of an original built-in exercise before families existed.</summary>
public sealed record LegacySeedShape(Equipment Equipment, bool LowerIsBetter);

/// <summary>
/// The equipment and "lower is better" the 54 original built-in exercises had before they became exercise families.
/// Used only by the one-time family migration to tell edited exercises from untouched ones. Never edit.
/// </summary>
public static class LegacySeedShapes
{
    public static IReadOnlyDictionary<Guid, LegacySeedShape> ById { get; } = new Dictionary<Guid, LegacySeedShape>
    {
        [Guid.Parse("0f1d0e0a-486f-4056-b130-7ccd1c75bfea")] = new(Equipment.Barbell, false), // Bench Press
        [Guid.Parse("f4db2900-db6d-4e63-930d-8a9588644cd2")] = new(Equipment.Barbell, false), // Incline Bench Press
        [Guid.Parse("efaf0c89-6fce-4f50-a394-1a36e1365944")] = new(Equipment.Dumbbell, false), // Dumbbell Bench Press
        [Guid.Parse("6dc65dda-b44f-4eb4-aa58-a15b150ddfe5")] = new(Equipment.Dumbbell, false), // Incline Dumbbell Press
        [Guid.Parse("7ef0773d-4c29-4874-8de6-003917e94239")] = new(Equipment.Dumbbell, false), // Dumbbell Fly
        [Guid.Parse("f7885957-4f32-468f-9191-66ca0ce99721")] = new(Equipment.Cable, false), // Cable Crossover
        [Guid.Parse("04113cf3-2106-4160-b1c4-80807c3e04a0")] = new(Equipment.Machine, false), // Chest Press Machine
        [Guid.Parse("61ed41de-d6bc-4f3a-b0fb-ab30cb847508")] = new(Equipment.Bodyweight, false), // Push-Up
        [Guid.Parse("ddfdc904-83a7-4409-9449-1473b87bb26a")] = new(Equipment.Bodyweight, false), // Dip
        [Guid.Parse("480aacee-9ab5-4acc-ab4f-31a202fb3f8a")] = new(Equipment.Machine, true), // Assisted Dip
        [Guid.Parse("af0afcaa-7d07-4335-a47b-299870cbcabf")] = new(Equipment.Bodyweight, false), // Pull-Up
        [Guid.Parse("cd642076-c6f9-44e3-a292-a06f67246afa")] = new(Equipment.Bodyweight, false), // Chin-Up
        [Guid.Parse("5c9f144a-eb9d-4eb0-beb4-7f0983d3a74f")] = new(Equipment.Machine, true), // Assisted Pull-Up
        [Guid.Parse("0597024b-00a1-49f3-8d1d-aedf087e887b")] = new(Equipment.Cable, false), // Lat Pulldown
        [Guid.Parse("6e0f005b-e87a-4a5f-bfad-cb682a2e2892")] = new(Equipment.Barbell, false), // Barbell Row
        [Guid.Parse("e05e53ce-c967-4dda-bf01-b9043bfe4494")] = new(Equipment.Dumbbell, false), // Dumbbell Row
        [Guid.Parse("017e231a-f10c-4080-b183-73e2850b7706")] = new(Equipment.Cable, false), // Seated Cable Row
        [Guid.Parse("473c2d32-4531-4138-ac32-cd52321d0a9b")] = new(Equipment.Cable, false), // Face Pull
        [Guid.Parse("3e6172fb-9a7a-45b2-9acc-eb1ed1def623")] = new(Equipment.Dumbbell, false), // Shrug
        [Guid.Parse("022a4c75-1b62-4886-83c7-61e36bd0d1a9")] = new(Equipment.Barbell, false), // Deadlift
        [Guid.Parse("0474b4d2-bc98-44f8-8168-478bde73be4e")] = new(Equipment.Bodyweight, false), // Back Extension
        [Guid.Parse("4caba955-c547-4d34-b61c-1cbc821937b2")] = new(Equipment.Barbell, false), // Overhead Press
        [Guid.Parse("cdfdfab0-caac-4cbc-a521-05f3cf242b0e")] = new(Equipment.Dumbbell, false), // Dumbbell Shoulder Press
        [Guid.Parse("d9fcfe80-6e91-441c-80a3-ac0927b47130")] = new(Equipment.Dumbbell, false), // Lateral Raise
        [Guid.Parse("aa31b19e-12f6-4106-8ca6-3613a384fa8c")] = new(Equipment.Dumbbell, false), // Rear Delt Fly
        [Guid.Parse("846be767-a194-4d04-bd36-00f3f6e72711")] = new(Equipment.Dumbbell, false), // Biceps Curl
        [Guid.Parse("31074d80-c04b-4593-85f3-f63ede936a28")] = new(Equipment.Barbell, false), // Barbell Curl
        [Guid.Parse("22929475-284d-40d0-96bd-13e4c4b272ea")] = new(Equipment.Dumbbell, false), // Hammer Curl
        [Guid.Parse("2ed6c5d7-3509-4506-9c28-fb0f51f085b1")] = new(Equipment.Cable, false), // Triceps Pushdown
        [Guid.Parse("adfcb409-f69c-49e7-8543-cf8aa5aa8f1c")] = new(Equipment.Dumbbell, false), // Overhead Triceps Extension
        [Guid.Parse("0e11e85a-9f59-4b14-a329-94ff566ee4a4")] = new(Equipment.Barbell, false), // Skull Crusher
        [Guid.Parse("a6b0f9ba-510f-4076-ac73-34eee39a006c")] = new(Equipment.Dumbbell, false), // Wrist Curl
        [Guid.Parse("ab1ee3fd-dcb6-4a8e-a96d-a9f36ec3b034")] = new(Equipment.Barbell, false), // Squat
        [Guid.Parse("3e08b2a1-335b-4dad-85d1-35d8876ac758")] = new(Equipment.Barbell, false), // Front Squat
        [Guid.Parse("9ed4d533-3186-4ad5-a0f7-a8a2a43264ab")] = new(Equipment.Machine, false), // Leg Press
        [Guid.Parse("fe1957c5-651d-40e6-88af-676df4da4d38")] = new(Equipment.Dumbbell, false), // Bulgarian Split Squat
        [Guid.Parse("3e9c257c-bc28-447c-9b50-dd1038a8654a")] = new(Equipment.Machine, false), // Leg Extension
        [Guid.Parse("1479567d-aa47-4983-8175-1016351e0ef2")] = new(Equipment.Barbell, false), // Romanian Deadlift
        [Guid.Parse("a16e6caf-393b-4864-9d1e-3def241862f4")] = new(Equipment.Machine, false), // Leg Curl
        [Guid.Parse("f2d4e416-94f1-4a0c-b96e-7be33b35db01")] = new(Equipment.Barbell, false), // Hip Thrust
        [Guid.Parse("4a2903fe-5896-4245-ad36-36f2cf337b2b")] = new(Equipment.Machine, false), // Adductor Machine
        [Guid.Parse("25001931-58ca-449a-ad6a-386f11927b3d")] = new(Equipment.Machine, false), // Calf Raise
        [Guid.Parse("56279035-75e6-4fac-aacb-b3102bde0f42")] = new(Equipment.Bodyweight, false), // Plank
        [Guid.Parse("7e9a6aad-afa1-4f5c-90bd-e37b05c01f92")] = new(Equipment.Bodyweight, false), // Hanging Leg Raise
        [Guid.Parse("0e2a6820-ffeb-4236-95dd-2329bbd8990b")] = new(Equipment.Cable, false), // Cable Crunch
        [Guid.Parse("15c96557-26bc-496f-80ef-16b417074da0")] = new(Equipment.Bodyweight, false), // Russian Twist
        [Guid.Parse("278ad333-a424-43c0-a3a1-4dd42153961e")] = new(Equipment.Machine, false), // Incline Chest Press
        [Guid.Parse("a12dea84-9ac6-4aa3-8b66-524d1084ebc4")] = new(Equipment.Cable, false), // Cable Chest Press
        [Guid.Parse("5889bb75-9fcd-4dc2-97f8-aaac1b5d9790")] = new(Equipment.Machine, false), // Shoulder Press Machine
        [Guid.Parse("5bf7efc1-e682-4a1b-8946-0fdae9035378")] = new(Equipment.Cable, false), // Bayesian Curl
        [Guid.Parse("a28b9249-37ae-4fdb-80f0-cc797d710507")] = new(Equipment.Cable, false), // Cable Hammer Curl
        [Guid.Parse("9c0ec12f-eb0b-4aac-b227-6ac9ff482c50")] = new(Equipment.Cable, false), // Cable Wrist Curl
        [Guid.Parse("da3187a6-b61c-48a5-ba3f-3bb72b21f1cd")] = new(Equipment.Barbell, false), // Barbell Upright Row
        [Guid.Parse("7dc2a574-17ed-407d-b9d5-2b41641d30de")] = new(Equipment.Cable, false), // Overhead Cable Triceps Extension
    };
}
