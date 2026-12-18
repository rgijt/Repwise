using System.Text.RegularExpressions;
using Repwise.Core.Domain;

namespace Repwise.Web.Services;

public static partial class DisplayNames
{
    /// <summary>"RearDelts" → "Rear delts".</summary>
    public static string Of(Muscle muscle) => Humanize(muscle.ToString());

    public static string Of(BodyPart part) => part.ToString();

    public static string Of(Equipment equipment) => equipment.ToString();

    private static string Humanize(string pascal)
    {
        var words = WordStart().Replace(pascal, " $1").ToLowerInvariant();
        return char.ToUpperInvariant(words[0]) + words[1..];
    }

    [GeneratedRegex("(?<!^)([A-Z])")]
    private static partial Regex WordStart();
}
