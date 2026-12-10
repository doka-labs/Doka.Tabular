namespace Doka.Tabular;

public static partial class TabularTimeColumnExtensions
{
    /// <param name="builder">The field builder.</param>
    extension<TBuilder>(
        TabularValueBuilder<DateTime, TBuilder> builder
    )
        where TBuilder : TabularValueBuilder<DateTime, TBuilder>
    {
        /// <summary>Sets the one exact text format; ISO and culture input no longer apply.</summary>
        /// <param name="format">The .NET custom format string.</param>
        /// <returns>The field builder.</returns>
        public TBuilder Format(
            string format
        )
        {
            ArgumentNullException.ThrowIfNull(builder);
            ArgumentException.ThrowIfNullOrEmpty(format);
            builder.Settings.TimeFormat = format;

            return builder.This;
        }

        /// <summary>Rounds to a positive step of whole ticks in both directions.</summary>
        /// <param name="step">The rounding step.</param>
        /// <param name="mode">Midpoint rule; the default is <see cref="MidpointRounding.ToEven" />.</param>
        /// <returns>The field builder.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="step" /> is not positive, or
        /// <paramref name="mode" /> is not a member of <see cref="MidpointRounding" />.
        /// </exception>
        public TBuilder Rounding(
            TimeSpan step,
            MidpointRounding mode = MidpointRounding.ToEven
        )
        {
            ArgumentNullException.ThrowIfNull(builder);
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(step, TimeSpan.Zero);
            DefinedEnum.ThrowIfUndefined(mode);
            builder.Settings.TimeRounding = new TimeRounding(step, mode);

            return builder.This;
        }

        /// <summary>Sets the named time zone of local times in the file, used in both directions.</summary>
        /// <param name="timeZone">The time zone of the file.</param>
        /// <returns>The field builder.</returns>
        public TBuilder FileTimeZone(
            TimeZoneInfo timeZone
        )
        {
            ArgumentNullException.ThrowIfNull(builder);
            ArgumentNullException.ThrowIfNull(timeZone);
            builder.Settings.FileTimeZone = timeZone;

            return builder.This;
        }

        /// <summary>
        /// Takes the time zone of local times in each row from a string column of the same map, used in both
        /// directions. The column holds an IANA or a Windows time zone ID; an empty zone uses the
        /// <c>FileTimeZone</c> of this field, if it has one.
        /// </summary>
        /// <param name="zoneColumn">The key of the column that holds the time zone ID.</param>
        /// <returns>The field builder.</returns>
        public TBuilder FileTimeZoneFrom(
            ColumnKey zoneColumn
        )
        {
            ArgumentNullException.ThrowIfNull(builder);
            ArgumentNullException.ThrowIfNull(zoneColumn);
            builder.Settings.FileTimeZoneColumn = zoneColumn;

            return builder.This;
        }

        /// <summary>Resolves a local time that occurs twice in the file time zone.</summary>
        /// <param name="resolution">Earlier or later occurrence.</param>
        /// <returns>The field builder.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="resolution" /> is not a member of <see cref="AmbiguousTimeResolution" />.
        /// </exception>
        public TBuilder ResolveAmbiguousTime(
            AmbiguousTimeResolution resolution
        )
        {
            ArgumentNullException.ThrowIfNull(builder);
            DefinedEnum.ThrowIfUndefined(resolution);
            builder.Settings.AmbiguousTimeResolution = resolution;

            return builder.This;
        }

        /// <summary>Shifts a local time in a daylight-saving gap by the length of the gap.</summary>
        /// <returns>The field builder.</returns>
        public TBuilder ShiftInvalidTime()
        {
            ArgumentNullException.ThrowIfNull(builder);
            builder.Settings.ShiftInvalidTime = true;

            return builder.This;
        }

        /// <summary>Declares the native Excel column as UTC instead of zoneless.</summary>
        /// <returns>The field builder.</returns>
        public TBuilder ExcelAsUtc()
        {
            ArgumentNullException.ThrowIfNull(builder);
            builder.Settings.ExcelAsUtc = true;

            return builder.This;
        }

        /// <summary>Accepts Excel serial numbers without a date or time format.</summary>
        /// <returns>The field builder.</returns>
        public TBuilder AllowExcelSerialNumbers()
        {
            ArgumentNullException.ThrowIfNull(builder);
            builder.Settings.AllowExcelSerialNumbers = true;

            return builder.This;
        }
    }

    /// <param name="builder">The field builder.</param>
    extension<TBuilder>(
        TabularValueBuilder<DateTime?, TBuilder> builder
    )
        where TBuilder : TabularValueBuilder<DateTime?, TBuilder>
    {
        /// <summary>Sets the one exact text format; ISO and culture input no longer apply.</summary>
        /// <param name="format">The .NET custom format string.</param>
        /// <returns>The field builder.</returns>
        public TBuilder Format(
            string format
        )
        {
            ArgumentNullException.ThrowIfNull(builder);
            ArgumentException.ThrowIfNullOrEmpty(format);
            builder.Settings.TimeFormat = format;

            return builder.This;
        }

        /// <summary>Rounds to a positive step of whole ticks in both directions.</summary>
        /// <param name="step">The rounding step.</param>
        /// <param name="mode">Midpoint rule; the default is <see cref="MidpointRounding.ToEven" />.</param>
        /// <returns>The field builder.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="step" /> is not positive, or
        /// <paramref name="mode" /> is not a member of <see cref="MidpointRounding" />.
        /// </exception>
        public TBuilder Rounding(
            TimeSpan step,
            MidpointRounding mode = MidpointRounding.ToEven
        )
        {
            ArgumentNullException.ThrowIfNull(builder);
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(step, TimeSpan.Zero);
            DefinedEnum.ThrowIfUndefined(mode);
            builder.Settings.TimeRounding = new TimeRounding(step, mode);

            return builder.This;
        }

        /// <summary>Sets the named time zone of local times in the file, used in both directions.</summary>
        /// <param name="timeZone">The time zone of the file.</param>
        /// <returns>The field builder.</returns>
        public TBuilder FileTimeZone(
            TimeZoneInfo timeZone
        )
        {
            ArgumentNullException.ThrowIfNull(builder);
            ArgumentNullException.ThrowIfNull(timeZone);
            builder.Settings.FileTimeZone = timeZone;

            return builder.This;
        }

        /// <summary>
        /// Takes the time zone of local times in each row from a string column of the same map, used in both
        /// directions. The column holds an IANA or a Windows time zone ID; an empty zone uses the
        /// <c>FileTimeZone</c> of this field, if it has one.
        /// </summary>
        /// <param name="zoneColumn">The key of the column that holds the time zone ID.</param>
        /// <returns>The field builder.</returns>
        public TBuilder FileTimeZoneFrom(
            ColumnKey zoneColumn
        )
        {
            ArgumentNullException.ThrowIfNull(builder);
            ArgumentNullException.ThrowIfNull(zoneColumn);
            builder.Settings.FileTimeZoneColumn = zoneColumn;

            return builder.This;
        }

        /// <summary>Resolves a local time that occurs twice in the file time zone.</summary>
        /// <param name="resolution">Earlier or later occurrence.</param>
        /// <returns>The field builder.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="resolution" /> is not a member of <see cref="AmbiguousTimeResolution" />.
        /// </exception>
        public TBuilder ResolveAmbiguousTime(
            AmbiguousTimeResolution resolution
        )
        {
            ArgumentNullException.ThrowIfNull(builder);
            DefinedEnum.ThrowIfUndefined(resolution);
            builder.Settings.AmbiguousTimeResolution = resolution;

            return builder.This;
        }

        /// <summary>Shifts a local time in a daylight-saving gap by the length of the gap.</summary>
        /// <returns>The field builder.</returns>
        public TBuilder ShiftInvalidTime()
        {
            ArgumentNullException.ThrowIfNull(builder);
            builder.Settings.ShiftInvalidTime = true;

            return builder.This;
        }

        /// <summary>Declares the native Excel column as UTC instead of zoneless.</summary>
        /// <returns>The field builder.</returns>
        public TBuilder ExcelAsUtc()
        {
            ArgumentNullException.ThrowIfNull(builder);
            builder.Settings.ExcelAsUtc = true;

            return builder.This;
        }

        /// <summary>Accepts Excel serial numbers without a date or time format.</summary>
        /// <returns>The field builder.</returns>
        public TBuilder AllowExcelSerialNumbers()
        {
            ArgumentNullException.ThrowIfNull(builder);
            builder.Settings.AllowExcelSerialNumbers = true;

            return builder.This;
        }
    }
}
