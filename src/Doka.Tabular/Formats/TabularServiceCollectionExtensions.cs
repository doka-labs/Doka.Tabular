using Doka.Tabular.Csv;
using Doka.Tabular.Excel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Doka.Tabular;

/// <summary>Registration of the formats and the common entry points in a dependency container.</summary>
[PublicAPI]
public static class TabularServiceCollectionExtensions
{
    /// <param name="services">The services of the application.</param>
    extension(
        IServiceCollection services
    )
    {
        /// <summary>
        /// Registers <see cref="CsvFormat" />, <see cref="ExcelFormat" />, <see cref="TabularImport" />, and
        /// <see cref="TabularExport" /> as singletons with the default settings. With the default
        /// <see cref="TabularServiceOptions.UseContainerServices" /> the formats take the <see cref="ILoggerFactory" />
        /// and the <see cref="TimeProvider" /> of the container when it has them and keep the defaults of the format
        /// settings otherwise. A type that is already registered keeps its registration, so a second call adds
        /// nothing.
        /// </summary>
        /// <returns>The services.</returns>
        public IServiceCollection AddTabular()
        {
            ArgumentNullException.ThrowIfNull(services);
            Register(services, new TabularServiceOptions());

            return services;
        }

        /// <summary>
        /// Registers <see cref="CsvFormat" />, <see cref="ExcelFormat" />, <see cref="TabularImport" />, and
        /// <see cref="TabularExport" /> as singletons with the given settings. When
        /// <see cref="TabularServiceOptions.UseContainerServices" /> is <see langword="true" /> (the default), the
        /// formats take the <see cref="ILoggerFactory" /> and the <see cref="TimeProvider" /> of the container when it
        /// has them, and a logger factory or time provider set in <see cref="TabularServiceOptions.Csv" /> or
        /// <see cref="TabularServiceOptions.Excel" /> is not used; when the container lacks one, the value of the
        /// format settings stays. When it is <see langword="false" />, the format settings are used exactly as given.
        /// A type that is already registered keeps its registration, so a second call adds nothing.
        /// </summary>
        /// <param name="configure">Sets the settings of the formats; it runs once, during this call.</param>
        /// <returns>The services.</returns>
        public IServiceCollection AddTabular(
            Action<TabularServiceOptions> configure
        )
        {
            ArgumentNullException.ThrowIfNull(services);
            ArgumentNullException.ThrowIfNull(configure);
            var options = new TabularServiceOptions();
            configure(options);
            Register(services, options);

            return services;
        }
    }

    private static void Register(
        IServiceCollection services,
        TabularServiceOptions options
    )
    {
        var csv = options.Csv;
        var excel = options.Excel;
        var useContainer = options.UseContainerServices;
        services.TryAddSingleton(provider => new CsvFormat(
            useContainer
                ? csv with
                {
                    Diagnostics = DiagnosticsOf(csv.Diagnostics, provider),
                    TimeProvider = provider.GetService<TimeProvider>() ?? csv.TimeProvider,
                }
                : csv));

        services.TryAddSingleton(provider => new ExcelFormat(
            useContainer
                ? excel with
                {
                    Diagnostics = DiagnosticsOf(excel.Diagnostics, provider),
                    TimeProvider = provider.GetService<TimeProvider>() ?? excel.TimeProvider,
                }
                : excel));

        services.TryAddSingleton(provider => new TabularImport(
            provider.GetRequiredService<CsvFormat>(),
            provider.GetRequiredService<ExcelFormat>()));

        services.TryAddSingleton(provider => new TabularExport(
            provider.GetRequiredService<CsvFormat>(),
            provider.GetRequiredService<ExcelFormat>()));
    }

    private static TabularDiagnosticsOptions? DiagnosticsOf(
        TabularDiagnosticsOptions? diagnostics,
        IServiceProvider provider
    ) => provider.GetService<ILoggerFactory>() is { } container
        ? (diagnostics ?? new TabularDiagnosticsOptions()) with { LoggerFactory = container }
        : diagnostics;
}
