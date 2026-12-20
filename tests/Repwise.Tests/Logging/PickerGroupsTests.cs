using Repwise.Core.Domain;
using Repwise.Core.Logging;

namespace Repwise.Tests.Logging;

public class PickerGroupsTests
{
    private static IReadOnlyList<FamilyGroup> Build(string query, IReadOnlyList<Exercise>? exercises = null) =>
        PickerGroups.Build(SeedCatalog.Families, exercises ?? SeedCatalog.Exercises, query);

    [Fact]
    public void Search_FamilyName_ShowsAllVariations()
    {
        var group = Assert.Single(Build("hammer curl"), g => g.Family.Name == "Hammer Curl");
        Assert.Equal(6, group.Variations.Count);
    }

    [Fact]
    public void Search_VariationWord_ShowsOnlyMatches()
    {
        var groups = Build("rope");
        var hammer = Assert.Single(groups, g => g.Family.Name == "Hammer Curl");
        Assert.Equal(["Rope Cable Hammer Curl", "Single Arm Rope Cable Hammer Curl"], hammer.Variations.Select(v => v.Name));
        var pushdown = Assert.Single(groups, g => g.Family.Name == "Triceps Pushdown");
        Assert.Equal(["Rope Cable Triceps Pushdown"], pushdown.Variations.Select(v => v.Name));
    }

    [Fact]
    public void Search_NoMatch_Empty() => Assert.Empty(Build("zzzz nothing"));

    [Fact]
    public void ArchivedVariations_Hidden_AndFamilyWithNoneLeft_Dropped()
    {
        var family = SeedCatalog.Families.First(f => f.Name == "Hammer Curl");
        var active = SeedCatalog.Exercises.Where(e => e.FamilyId != family.Id).ToList();
        Assert.DoesNotContain(Build("", active), g => g.Family.Id == family.Id);

        var oneLeft = active.Concat(SeedCatalog.Exercises.Where(e => e.FamilyId == family.Id).Take(1)).ToList();
        Assert.Single(Build("", oneLeft).First(g => g.Family.Id == family.Id).Variations);
    }

    [Fact]
    public void Browse_EmptyQuery_AllFamiliesWithVariations()
    {
        var groups = Build("  ");
        Assert.Equal(SeedCatalog.Families.Count, groups.Count);
        Assert.Equal(SeedCatalog.Exercises.Count, groups.Sum(g => g.Variations.Count));
        Assert.Equal(groups.Select(g => g.Family.Name).OrderBy(n => n, StringComparer.CurrentCulture), groups.Select(g => g.Family.Name));
    }
}
