using Repwise.Core.Domain;

namespace Repwise.Tests.Domain;

public class MuscleGroupsTests
{
    [Fact]
    public void EveryMuscle_BelongsToExactlyOneBodyPart()
    {
        foreach (var muscle in Enum.GetValues<Muscle>())
        {
            var owners = Enum.GetValues<BodyPart>().Where(b => MuscleGroups.MusclesOf(b).Contains(muscle)).ToList();
            Assert.Single(owners);
            Assert.Equal(owners[0], MuscleGroups.BodyPartOf(muscle));
        }
    }

    [Fact]
    public void Back_ContainsExpectedMuscles()
    {
        Assert.Equal([Muscle.Lats, Muscle.UpperBack, Muscle.LowerBack, Muscle.Traps], MuscleGroups.MusclesOf(BodyPart.Back));
    }
}
