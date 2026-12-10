using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Doka.Tabular;

/// <summary>Logging settings of a format instance or journal.</summary>
[PublicAPI]
public sealed record TabularDiagnosticsOptions
{
    /// <summary>Gets the logger factory; the default is <see cref="NullLoggerFactory.Instance" />. <see langword="null" /> is a configuration error.</summary>
    public ILoggerFactory? LoggerFactory { get; init; } = NullLoggerFactory.Instance;
}
