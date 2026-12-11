using BenchmarkDotNet.Configs;

namespace Doka.Tabular.Benchmarks;

/// <summary>
/// The report columns of every profile benchmark: profile version and parameters, input file size, and the versions of
/// Tabular, the runtime, EF Core, and the SQLite provider.
/// </summary>
public sealed class ProfileConfig : ManualConfig
{
    public ProfileConfig()
    {
        AddColumn([.. ProfileColumn.All]);
    }
}
