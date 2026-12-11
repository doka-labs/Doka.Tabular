namespace Doka.Tabular;

/// <summary>
/// The staged values of one key: the complete keys in file order, the rows with an empty part, and the position
/// of a row whose key could not be read; no row from there on is staged for this key.
/// </summary>
internal sealed class StagedKey
{
    private readonly CancellationToken _cancellationToken;
    private readonly int _roleIndex = -1;

    [RequiresDynamicCode("The key reader is compiled from an expression tree at run time.")]
    [RequiresUnreferencedCode("The key reader binds the key property by reflection.")]
    public StagedKey(
        TabularSourceKey key,
        IReadOnlyList<ShapeRole> roles,
        CancellationToken cancellationToken
    )
    {
        Key = key;
        _cancellationToken = cancellationToken;
        for (var index = 0; index < roles.Count; index++)
        {
            var role = roles[index];
            if (role.Model.Type == key.ItemType
                && (key.Role is null || role.Identity == key.Role))
            {
                _roleIndex = index;
                break;
            }
        }

        try
        {
            // WHY: Fluent materialization stays explicit as ToArray or ToList instead of a spread.
            // ReSharper disable once UseCollectionExpression
            Columns = key
                .Parts
                .Select(part => part.CreateColumn(key.ItemType))
                .ToArray();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // WHY: A key whose reader cannot be built fails when its turn in the check comes, as before reading.
            Failure = KeyCheckEnd.Failed;
        }
    }

    public TabularSourceKey Key { get; }

    public KeyColumn[]? Columns { get; }

    /// <summary>Gets the positions of the rows with a complete key; the index is the index of the key values.</summary>
    public List<int> Keyed { get; } = [];

    public List<(int Position, int EmptyPart)> Incomplete { get; } = [];

    /// <summary>Gets how reading the key failed; <see cref="KeyCheckEnd.Applied" /> while it did not.</summary>
    public KeyCheckEnd Failure { get; private set; } = KeyCheckEnd.Applied;

    /// <summary>Gets the position of the row whose key could not be read; -1 before the first row.</summary>
    public int FailedAt { get; private set; } = -1;

    public void Stage(
        object item,
        int position
    )
    {
        if (Failure != KeyCheckEnd.Applied)
        {
            return;
        }

        try
        {
            var dto = item is TabularRow group
                ? group.Items[_roleIndex]
                : item;

            var emptyPart = -1;
            for (var part = 0; part < Columns!.Length && emptyPart < 0; part++)
            {
                if (!Columns[part]
                    .Stage(dto))
                {
                    emptyPart = part;
                }
            }

            if (emptyPart >= 0)
            {
                Incomplete.Add((position, emptyPart));

                return;
            }

            foreach (var column in Columns)
            {
                column.Commit();
            }

            Keyed.Add(position);
        }
        catch (OperationCanceledException) when (_cancellationToken.IsCancellationRequested)
        {
            Failure = KeyCheckEnd.Canceled;
            FailedAt = position;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // WHY: The key getter is application code; the check fails when it reaches this row.
            Failure = KeyCheckEnd.Failed;
            FailedAt = position;
        }
    }
}
