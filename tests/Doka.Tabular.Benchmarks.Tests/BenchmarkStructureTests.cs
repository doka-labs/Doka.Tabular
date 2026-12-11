using BenchmarkDotNet.Running;
using BenchmarkDotNet.Validators;

namespace Doka.Tabular.Benchmarks.Tests;

/// <summary>The benchmark declarations pass the BenchmarkDotNet validators before any measurement runs.</summary>
public sealed class BenchmarkStructureTests
{
    public static TheoryData<Type> Workloads => new(Types);

    private static Type[] Types { get; } = typeof(ReferenceProfile)
        .Assembly
        .GetTypes()
        .Where(type => type
            .GetMethods()
            .Any(method => method.IsDefined(typeof(BenchmarkAttribute))))
        .OrderBy(type => type.FullName, StringComparer.Ordinal)
        .ToArray();

    [Fact]
    public void Types_BenchmarkInventory_SeparatesFormatProcessingEfStorageAndFileStorage()
    {
        // Act
        var types = Types;

        // Assert
        Assert.Equal(
            [
                typeof(FileStoreBenchmarks), typeof(FormatExportBenchmarks), typeof(FormatImportBenchmarks),
                typeof(StorageBenchmarks),
            ],
            types);
    }

    [Theory]
    [MemberData(nameof(Workloads))]
    public async Task GetValidators_EveryWorkload_HasNoCriticalValidationError(
        Type type
    )
    {
        // Arrange
        await using var discovery = await BenchmarkConverter.TypeToBenchmarksAsync(
            type,
            null,
            TestContext.Current.CancellationToken);

        var validation = new ValidationParameters(discovery.BenchmarksCases, discovery.Config);
        var errors = new List<string>();

        // Act
        // WHY: Tests build Debug; the optimization check belongs to the explicit Release run of the benchmarks.
        foreach (var validator in discovery
            .Config
            .GetValidators()
            .Where(validator => validator is not JitOptimizationsValidator))
        {
            await foreach (var error in validator
                .ValidateAsync(validation)
                .WithCancellation(TestContext.Current.CancellationToken))
            {
                if (error.IsCritical)
                {
                    errors.Add(error.Message);
                }
            }
        }

        // Assert
        Assert.False(type.IsSealed);
        Assert.Empty(errors);
        Assert.NotEmpty(discovery.BenchmarksCases);
    }
}
