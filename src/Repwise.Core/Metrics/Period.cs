namespace Repwise.Core.Metrics;

/// <summary>An inclusive range of local dates.</summary>
public sealed record Period(DateOnly Start, DateOnly End)
{
    public decimal Weeks => (End.DayNumber - Start.DayNumber + 1) / 7m;

    public bool Contains(DateOnly date) => date >= Start && date <= End;
}

/// <summary>The time filters offered on Progression.</summary>
public enum PeriodChoice { AllTime, ThisWeek, LastWeek, FourWeeks, Custom }

public static class Periods
{
    /// <summary>The dates of <paramref name="choice"/>. The custom dates only count for Custom, in either order.</summary>
    public static Period For(PeriodChoice choice, DateOnly today, DateOnly customFrom, DateOnly customTo) => choice switch
    {
        PeriodChoice.ThisWeek => ThisWeek(today),
        PeriodChoice.LastWeek => LastWeek(today),
        PeriodChoice.FourWeeks => LastFourWeeks(today),
        PeriodChoice.Custom => customFrom <= customTo ? new(customFrom, customTo) : new(customTo, customFrom),
        _ => AllTime,
    };

    /// <summary>Monday..Sunday containing <paramref name="today"/>.</summary>
    public static Period ThisWeek(DateOnly today)
    {
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        return new(monday, monday.AddDays(6));
    }

    public static Period LastWeek(DateOnly today)
    {
        var thisWeek = ThisWeek(today);
        return new(thisWeek.Start.AddDays(-7), thisWeek.Start.AddDays(-1));
    }

    /// <summary>Every date there is.</summary>
    public static Period AllTime { get; } = new(DateOnly.MinValue, DateOnly.MaxValue);

    /// <summary>The 28 days ending today.</summary>
    public static Period LastFourWeeks(DateOnly today) => new(today.AddDays(-27), today);

    public static DateOnly LocalDate(DateTimeOffset instant, TimeZoneInfo timeZone) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, timeZone).DateTime);
}
