namespace Doka.Tabular;

/// <summary>Immutable structure of a built map, shared by all calls.</summary>
internal sealed class MapModel
{
    public MapModel(
        Type type,
        IReadOnlyList<MapMember> members,
        Func<RecordValues, object>? factory,
        IReadOnlyList<int> factoryReads,
        IReadOnlyList<ExpectedException> expectations,
        IReadOnlyList<CrossRule> rules
    )
    {
        Type = type;
        Members = members;
        Factory = factory;
        FactoryReads = factoryReads;
        Expectations = expectations;
        Rules = rules;
    }

    public Type Type { get; }

    public IReadOnlyList<MapMember> Members { get; }

    public Func<RecordValues, object>? Factory { get; }

    /// <summary>Gets the ordinals of the members the factory reads.</summary>
    public IReadOnlyList<int> FactoryReads { get; }

    private IReadOnlyList<ExpectedException> Expectations { get; }

    public IReadOnlyList<CrossRule> Rules { get; }

    public TabularErrorCode? FindExpectation(
        Exception exception
    )
    {
        // WHY: The first expectation in declaration order wins; no interface enumerator, no closure.
        // ReSharper disable once ForCanBeConvertedToForeach
        // ReSharper disable once LoopCanBeConvertedToQuery
        for (var index = 0; index < Expectations.Count; index++)
        {
            if (Expectations[index]
                .ExceptionType
                .IsInstanceOfType(exception))
            {
                return Expectations[index].Code;
            }
        }

        return null;
    }
}
