namespace Doka.Tabular;

internal abstract partial class TimeConverterBase<TValue>
    where TValue : struct, ISpanFormattable, IEquatable<TValue>
{
    /// <summary>
    /// Values that cover the parts of a format whose text depends on the value, such as AM and PM or the kind of a
    /// date and time; their date lies inside the range of <paramref name="calendar" />.
    /// </summary>
    protected abstract IEnumerable<TValue> Probes(
        Calendar calendar
    );

    /// <summary>
    /// Dates inside the range of the calendar that cover every text a date format takes from the culture: each month
    /// of a common and of a leap year (names and genitive names, full and abbreviated), each day of the week, and each
    /// era.
    /// </summary>
    protected static IEnumerable<DateTime> ProbeDates(
        Calendar calendar
    )
    {
        var start = StartDate(calendar);
        var dates = new HashSet<DateTime>();
        for (var day = 0; day < 7; day++)
        {
            AddDate(calendar, dates, start.AddDays(day));
        }

        AddMonthsOfCommonAndLeapYear(calendar, dates, start);

        // WHY: Indexed access reads the array without an enumerator; each era has its own name.
        // ReSharper disable once ForCanBeConvertedToForeach
        for (var eraIndex = 0; eraIndex < calendar.Eras.Length; eraIndex++)
        {
            AddFirstDay(calendar, dates, 2, 1, calendar.Eras[eraIndex]);
        }

        return dates;
    }

    /// <summary>The first day of each month of a common and of a leap year near <paramref name="start" />.</summary>
    private static void AddMonthsOfCommonAndLeapYear(
        Calendar calendar,
        HashSet<DateTime> dates,
        DateTime start
    )
    {
        // WHY: A calendar may name the months of a leap year differently, as the Hebrew calendar does with its leap
        // month; a common and a leap year near the start cover both sets of names.
        var era = calendar.GetEra(start);
        var startYear = calendar.GetYear(start);
        bool? covered = null;
        for (var offset = 0; offset <= 16; offset++)
        {
            var year = startYear
                + (offset % 2 == 0
                    ? offset / 2
                    : -(offset + 1) / 2);

            if (LeapYear(calendar, year, era) is not { } leap
                || leap == covered)
            {
                continue;
            }

            var months = calendar.GetMonthsInYear(year, era);
            for (var month = 1; month <= months; month++)
            {
                AddFirstDay(calendar, dates, year, month, era);
            }

            if (covered is not null)
            {
                break;
            }

            covered = leap;
        }
    }

    private static bool? LeapYear(
        Calendar calendar,
        int year,
        int era
    )
    {
        try
        {
            return calendar.IsLeapYear(year, era);
        }
        catch (ArgumentOutOfRangeException)
        {
            // WHY: A year outside the supported range of the calendar is no probe.
            return null;
        }
    }

    private static void AddFirstDay(
        Calendar calendar,
        HashSet<DateTime> dates,
        int year,
        int month,
        int era
    )
    {
        try
        {
            AddDate(
                calendar,
                dates,
                calendar.ToDateTime(
                    year,
                    month,
                    1,
                    0,
                    0,
                    0,
                    0,
                    era));
        }
        catch (ArgumentOutOfRangeException)
        {
            // WHY: A calendar need not have every month or era in its supported range; such a date is no probe.
        }
    }

    private static void AddDate(
        Calendar calendar,
        HashSet<DateTime> dates,
        DateTime date
    )
    {
        if (date >= calendar.MinSupportedDateTime
            && date.AddDays(1) <= calendar.MaxSupportedDateTime)
        {
            dates.Add(date.Date);
        }
    }

    private static DateTime StartDate(
        Calendar calendar
    )
    {
        var probe = new DateTime(2000, 1, 1);
        if (probe < calendar.MinSupportedDateTime)
        {
            return calendar.MinSupportedDateTime.Date.AddDays(1);
        }

        return probe.AddDays(7) > calendar.MaxSupportedDateTime
            ? calendar.MaxSupportedDateTime.Date.AddDays(-8)
            : probe;
    }
}
