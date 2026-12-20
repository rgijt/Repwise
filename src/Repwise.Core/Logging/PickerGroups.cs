using Repwise.Core.Domain;

namespace Repwise.Core.Logging;

/// <summary>A family with the variations the picker shows under it.</summary>
public sealed record FamilyGroup(ExerciseFamily Family, IReadOnlyList<Exercise> Variations);

public static class PickerGroups
{
    /// <summary>
    /// Families by name, variations by name. An empty query shows everything. Otherwise a family whose name matches
    /// shows all its variations, else only the variations that match. Families left with none are dropped.
    /// </summary>
    public static IReadOnlyList<FamilyGroup> Build(IReadOnlyList<ExerciseFamily> families, IReadOnlyList<Exercise> exercises, string query)
    {
        var q = query.Trim();
        var byFamily = exercises.Where(e => e.FamilyId is not null).ToLookup(e => e.FamilyId!.Value);

        return families
            .OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(f =>
            {
                var all = byFamily[f.Id];
                var shown = q.Length == 0 || Matches(f.Name, q) ? all : all.Where(e => Matches(e.Name, q));
                return new FamilyGroup(f, shown.OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase).ToList());
            })
            .Where(g => g.Variations.Count > 0)
            .ToList();
    }

    private static bool Matches(string name, string q) => name.Contains(q, StringComparison.CurrentCultureIgnoreCase);
}
