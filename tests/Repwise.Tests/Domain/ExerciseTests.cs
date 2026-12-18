using Repwise.Core.Domain;

namespace Repwise.Tests.Domain;

public class ExerciseTests
{
    [Theory]
    [InlineData(true, Equipment.Machine, ProgressionType.Assisted)]
    [InlineData(true, Equipment.Bodyweight, ProgressionType.Assisted)]
    [InlineData(false, Equipment.Bodyweight, ProgressionType.Bodyweight)]
    [InlineData(false, Equipment.Barbell, ProgressionType.Weighted)]
    public void ProgressionType_FollowsFlags(bool lowerIsBetter, Equipment equipment, ProgressionType expected)
    {
        var exercise = new Exercise { Id = Guid.NewGuid(), Name = "X", Equipment = equipment, LowerIsBetter = lowerIsBetter };
        Assert.Equal(expected, exercise.ProgressionType);
    }
}
