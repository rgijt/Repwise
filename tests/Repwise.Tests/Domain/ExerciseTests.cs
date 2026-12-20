using Repwise.Core.Domain;

namespace Repwise.Tests.Domain;

public class ExerciseTests
{
    [Theory]
    [InlineData(true, Equipment.Machine, ProgressionType.Assisted)]
    [InlineData(true, Equipment.Bodyweight, ProgressionType.Assisted)]
    [InlineData(false, Equipment.Bodyweight, ProgressionType.Bodyweight)]
    [InlineData(false, Equipment.Barbell, ProgressionType.Weighted)]
    [InlineData(false, Equipment.AssistedMachine, ProgressionType.Assisted)]
    public void ProgressionType_FollowsFlags(bool lowerIsBetter, Equipment equipment, ProgressionType expected)
    {
        var exercise = new Exercise { Id = Guid.NewGuid(), Name = "X", Equipment = equipment, LowerIsBetter = lowerIsBetter };
        Assert.Equal(expected, exercise.ProgressionType);
    }

    [Fact]
    public void EquipmentNumbers_NeverChange()
    {
        Assert.Equal(0, (int)Equipment.Barbell);
        Assert.Equal(1, (int)Equipment.Dumbbell);
        Assert.Equal(2, (int)Equipment.Machine);
        Assert.Equal(3, (int)Equipment.Cable);
        Assert.Equal(4, (int)Equipment.Bodyweight);
        Assert.Equal(5, (int)Equipment.Other);
        Assert.Equal(12, (int)Equipment.AssistedMachine);
    }
}
