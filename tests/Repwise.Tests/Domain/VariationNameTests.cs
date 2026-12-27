using Repwise.Core.Domain;

namespace Repwise.Tests.Domain;

public class VariationNameTests
{
    private static readonly MuscleTarget[] HammerCurl = [new(Muscle.Biceps, 1.0m), new(Muscle.Forearms, 0.5m)];
    private static readonly MuscleTarget[] Quads = [new(Muscle.Quads, 1.0m)];
    private static readonly MuscleTarget[] Lats = [new(Muscle.Lats, 1.0m)];

    [Theory]
    [InlineData(Equipment.Dumbbell, null, false, "Dumbbell Hammer Curl")]
    [InlineData(Equipment.Dumbbell, null, true, "Single Arm Dumbbell Hammer Curl")]
    [InlineData(Equipment.Cable, Attachment.Rope, false, "Rope Cable Hammer Curl")]
    [InlineData(Equipment.Cable, null, true, "Single Arm Cable Hammer Curl")]
    [InlineData(Equipment.Cable, Attachment.Rope, true, "Single Arm Rope Cable Hammer Curl")]
    [InlineData(Equipment.MultiGripBar, null, false, "Multi-Grip Bar Hammer Curl")]
    [InlineData(Equipment.Cable, Attachment.Other, false, "Cable Hammer Curl")]
    [InlineData(Equipment.Other, null, false, "Hammer Curl")]
    public void For_HammerCurl(Equipment eq, Attachment? att, bool single, string expected) =>
        Assert.Equal(expected, VariationName.For("Hammer Curl", HammerCurl, eq, att, single, false, null));

    [Fact]
    public void For_Bodyweight_LeavesEquipmentOut() =>
        Assert.Equal("Pull-Up", VariationName.For("Pull-Up", Lats, Equipment.Bodyweight, null, false, false, null));

    [Fact]
    public void For_AssistedMachine_SaysAssisted() =>
        Assert.Equal("Assisted Pull-Up", VariationName.For("Pull-Up", Lats, Equipment.AssistedMachine, null, false, false, null));

    [Fact]
    public void For_LegFamily_SaysSingleLeg() =>
        Assert.Equal("Single Leg Machine Leg Press", VariationName.For("Leg Press", Quads, Equipment.Machine, null, true, false, null));

    [Theory]
    [InlineData(Equipment.Cable, Attachment.Rope, true, true, Direction.Incline, "Single Arm Seated Incline Rope Cable Curl")]
    [InlineData(Equipment.Dumbbell, null, false, false, Direction.Decline, "Decline Dumbbell Curl")]
    [InlineData(Equipment.Dumbbell, null, false, true, null, "Seated Dumbbell Curl")]
    [InlineData(Equipment.Barbell, null, false, true, Direction.Incline, "Seated Incline Barbell Curl")]
    [InlineData(Equipment.Bodyweight, null, false, true, Direction.Decline, "Seated Decline Curl")]
    public void For_SeatedAndDirection(Equipment eq, Attachment? att, bool single, bool seated, Direction? direction, string expected) =>
        Assert.Equal(expected, VariationName.For("Curl", HammerCurl, eq, att, single, seated, direction));

    [Fact]
    public void For_LegFamily_SingleLegSeated() =>
        Assert.Equal("Single Leg Seated Machine Extension",
            VariationName.For("Extension", Quads, Equipment.Machine, null, true, true, null));

    [Fact]
    public void Labels()
    {
        Assert.Equal("EZ Bar", EquipmentInfo.Label(Equipment.EzBar));
        Assert.Equal("V-Bar", EquipmentInfo.Label(Attachment.VBar));
        Assert.Equal("Handle / none", EquipmentInfo.Label((Attachment?)null));
    }

    [Fact]
    public void UiOrder_HasEveryEquipmentOnce()
    {
        Equipment[] expected =
        [
            Equipment.Barbell, Equipment.EzBar, Equipment.MultiGripBar, Equipment.TrapBar, Equipment.SmithMachine,
            Equipment.Dumbbell, Equipment.Kettlebell, Equipment.Cable, Equipment.Machine, Equipment.AssistedMachine,
            Equipment.ResistanceBand, Equipment.Bodyweight, Equipment.Other,
        ];
        Assert.Equal(expected, EquipmentInfo.UiOrder);
        Assert.Equal(Enum.GetValues<Equipment>().Length, EquipmentInfo.UiOrder.Distinct().Count());
    }

    [Theory]
    [InlineData(Equipment.Barbell, false)]
    [InlineData(Equipment.Dumbbell, true)]
    [InlineData(Equipment.Machine, true)]
    [InlineData(Equipment.Cable, true)]
    [InlineData(Equipment.Bodyweight, true)]
    [InlineData(Equipment.Other, true)]
    [InlineData(Equipment.EzBar, false)]
    [InlineData(Equipment.MultiGripBar, false)]
    [InlineData(Equipment.TrapBar, false)]
    [InlineData(Equipment.SmithMachine, false)]
    [InlineData(Equipment.Kettlebell, true)]
    [InlineData(Equipment.ResistanceBand, true)]
    [InlineData(Equipment.AssistedMachine, false)]
    public void AllowsSingleArm(Equipment equipment, bool expected) =>
        Assert.Equal(expected, EquipmentInfo.AllowsSingleArm(equipment));
}
