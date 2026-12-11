using Doka.Tabular.Csv;
using Doka.Tabular.Excel;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Doka.Tabular;

/// <summary>Settings of the formats that <see cref="TabularServiceCollectionExtensions" /> registers.</summary>
[PublicAPI]
public sealed class TabularServiceOptions
{
    /// <summary>
    /// Gets or sets the settings of the registered <see cref="CsvFormat" />. While
    /// <see cref="UseContainerServices" /> is <see langword="true" />, the logger factory and the time provider of
    /// the container replace the ones set here; a value set here is used only when the container lacks the service.
    /// </summary>
    public CsvFormatOptions Csv { get; set; } = new();

    /// <summary>
    /// Gets or sets the settings of the registered <see cref="ExcelFormat" />. While
    /// <see cref="UseContainerServices" /> is <see langword="true" />, the logger factory and the time provider of
    /// the container replace the ones set here; a value set here is used only when the container lacks the service.
    /// </summary>
    public ExcelFormatOptions Excel { get; set; } = new();

    /// <summary>
    /// Gets or sets whether the registered formats take the <see cref="ILoggerFactory" /> and the
    /// <see cref="TimeProvider" /> of the container; the default is <see langword="true" />.
    /// </summary>
    /// <remarks>
    /// When <see langword="true" />, each format always takes the logger factory and the time provider of the
    /// container when the container has them, and the logger factory and time provider set in <see cref="Csv" /> and
    /// <see cref="Excel" /> are not used; when the container lacks one, the value of the format settings stays. When
    /// <see langword="false" />, the format settings are used exactly as given: a
    /// <see cref="NullLoggerFactory.Instance" /> keeps the format silent even when the container has a logger factory,
    /// and a <see langword="null" /> stays the configuration error the format reports.
    /// </remarks>
    public bool UseContainerServices { get; set; } = true;
}
