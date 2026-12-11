namespace Doka.Tabular;

/// <summary>
/// The duplicate check of one table against every source key. It keeps the typed key values and the coordinates of
/// the valid rows, not the rows, so that a table can be checked while it is read and written in a second pass. The
/// valid rows are staged in file order; <see cref="Resolve(ErrorCollector)" /> then rejects incomplete and repeated keys, key by key.
/// </summary>
internal sealed class SourceKeyCheck
{
    private readonly CancellationToken _cancellationToken;
    private readonly StagedKey[] _keys;
    private readonly List<RowSpot> _rows = [];
    private readonly TabularSheetName? _sheetName;

    /// <summary>Creates the check of one table; a key whose reader cannot be built fails when it is resolved.</summary>
    /// <param name="keys">The source keys of the call and of the write target, in check order.</param>
    /// <param name="roles">The roles of the import shape, to find the record a key reads.</param>
    /// <param name="sheetName">The sheet of the table; <see langword="null" /> for CSV.</param>
    /// <param name="cancellationToken">The token of the call; it ends the check as canceled.</param>
    [RequiresDynamicCode("The key reader is compiled from an expression tree at run time.")]
    [RequiresUnreferencedCode("The key reader binds the key property by reflection.")]
    public SourceKeyCheck(
        IReadOnlyList<TabularSourceKey> keys,
        IReadOnlyList<ShapeRole> roles,
        TabularSheetName? sheetName,
        CancellationToken cancellationToken
    )
    {
        _sheetName = sheetName;
        _cancellationToken = cancellationToken;

        // WHY: Fluent materialization stays explicit as ToArray or ToList instead of a spread.
        // ReSharper disable once UseCollectionExpression
        _keys = keys
            .Select(key => new StagedKey(key, roles, cancellationToken))
            .ToArray();
    }

    /// <summary>Stages the key values of the next valid row in file order.</summary>
    public void Stage(
        object item,
        long rowNumber,
        long recordNumber
    )
    {
        var position = _rows.Count;
        _rows.Add(new RowSpot(rowNumber, recordNumber));
        foreach (var key in _keys)
        {
            key.Stage(item, position);
        }
    }

    /// <summary>
    /// Checks the staged rows against every key in order and reports incomplete and repeated keys; each key checks
    /// every row, so a row a first key rejects can still repeat the value of a second. A key whose reader or comparer
    /// throws ends the check with the fatal error of the call.
    /// </summary>
    /// <param name="errors">The errors of the call.</param>
    /// <returns>How the check ended and the positions of the rejected rows.</returns>
    public (KeyCheckEnd End, bool[] Rejected) Resolve(
        ErrorCollector errors
    )
    {
        var rejected = new bool[_rows.Count];
        foreach (var key in _keys)
        {
            KeyCheckEnd end;
            try
            {
                end = Resolve(key, errors, rejected);
            }
            catch (OperationCanceledException) when (_cancellationToken.IsCancellationRequested)
            {
                // WHY: A comparer that observes the canceled token of the call ends the check as canceled.
                end = KeyCheckEnd.Canceled;
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                // WHY: The key getter and comparer are application code; the unfinished check releases no row.
                end = KeyCheckEnd.Failed;
            }

            if (end == KeyCheckEnd.Failed)
            {
                errors.AddFatal(
                    TabularError.Create(
                        TabularErrorCodes.Callback.Failed,
                        TabularErrorKind.Technical,
                        "A key or comparer of the source key threw an exception.",
                        new TabularErrorLocation { SheetName = _sheetName }));
            }

            if (end != KeyCheckEnd.Applied)
            {
                return (end, rejected);
            }
        }

        return (KeyCheckEnd.Applied, rejected);
    }

    /// <summary>The coordinates of the staged row at <paramref name="position" />.</summary>
    public (long RowNumber, long RecordNumber) RowAt(
        int position
    ) => (_rows[position].RowNumber, _rows[position].RecordNumber);

    /// <summary>Rejects the rows with an incomplete key, then every row of a group of equal keys.</summary>
    private KeyCheckEnd Resolve(
        StagedKey key,
        ErrorCollector errors,
        bool[] rejected
    )
    {
        if (key is { Failure: KeyCheckEnd.Failed, FailedAt: < 0 })
        {
            return KeyCheckEnd.Failed;
        }

        var incomplete = 0;
        for (var position = 0; position < _rows.Count; position++)
        {
            if (_cancellationToken.IsCancellationRequested)
            {
                return KeyCheckEnd.Canceled;
            }

            if (position == key.FailedAt)
            {
                return key.Failure;
            }

            if (incomplete < key.Incomplete.Count
                && key.Incomplete[incomplete].Position == position)
            {
                errors.Add(
                    TabularError.Create(
                        TabularErrorCodes.Key.Incomplete,
                        TabularErrorKind.Data,
                        "A part of the source key is empty.",
                        Location(position, key.Key.Parts[key.Incomplete[incomplete].EmptyPart].Path)));

                rejected[position] = true;
                incomplete++;
            }
        }

        return RejectDuplicates(key, errors, rejected);
    }

    /// <summary>
    /// Groups the complete keys and rejects every row of a group of equal keys; each error names the other rows of
    /// the group. Only groups with repeated keys keep their members.
    /// </summary>
    private KeyCheckEnd RejectDuplicates(
        StagedKey key,
        ErrorCollector errors,
        bool[] rejected
    )
    {
        var keyed = key.Keyed;
        var byKey = new Dictionary<int, int>(new KeyComparer(key.Columns!));
        var groupOf = new int[keyed.Count];
        List<int> sizes = [];
        for (var index = 0; index < keyed.Count; index++)
        {
            // WHY: Comparing keys is the long part of the check; a canceled call stops here.
            if (_cancellationToken.IsCancellationRequested)
            {
                return KeyCheckEnd.Canceled;
            }

            if (!byKey.TryGetValue(index, out var group))
            {
                group = sizes.Count;
                byKey.Add(index, group);
                sizes.Add(0);
            }

            groupOf[index] = group;
            sizes[group]++;
        }

        var members = new Dictionary<int, List<int>>();
        for (var index = 0; index < keyed.Count; index++)
        {
            if (sizes[groupOf[index]] < 2)
            {
                continue;
            }

            if (!members.TryGetValue(groupOf[index], out var group))
            {
                group = [];
                members.Add(groupOf[index], group);
            }

            group.Add(keyed[index]);
        }

        for (var group = 0; group < sizes.Count; group++)
        {
            // WHY: Also a comparison of the last key or the building of the details can see the cancellation.
            if (_cancellationToken.IsCancellationRequested)
            {
                return KeyCheckEnd.Canceled;
            }

            if (members.TryGetValue(group, out var duplicates)
                && !RejectGroup(duplicates, key.Key, errors, rejected))
            {
                return KeyCheckEnd.Canceled;
            }
        }

        return _cancellationToken.IsCancellationRequested
            ? KeyCheckEnd.Canceled
            : KeyCheckEnd.Applied;
    }

    /// <summary>Rejects every row of a group of equal keys; <see langword="false" /> when the call was canceled.</summary>
    private bool RejectGroup(
        List<int> members,
        TabularSourceKey key,
        ErrorCollector errors,
        bool[] rejected
    )
    {
        // WHY: Lists are read by index throughout Tabular; foreach is kept for arrays, spans, and sequences.
        // ReSharper disable once ForCanBeConvertedToForeach
        for (var rowIndex = 0; rowIndex < members.Count; rowIndex++)
        {
            // WHY: A group of n equal keys builds n * (n - 1) related locations; a canceled call stops per row.
            if (_cancellationToken.IsCancellationRequested)
            {
                return false;
            }

            // WHY: A group of n equal keys names n - 1 other rows per error; they are built only for a kept detail.
            List<TabularErrorLocation> related = [];
            if (errors.KeepsNextDetail)
            {
                // WHY: Lists are read by index throughout Tabular; foreach is kept for arrays, spans, and sequences.
                // ReSharper disable once ForCanBeConvertedToForeach
                for (var otherIndex = 0; otherIndex < members.Count; otherIndex++)
                {
                    if (otherIndex != rowIndex)
                    {
                        related.Add(Location(members[otherIndex], null));
                    }
                }
            }

            errors.Add(
                TabularError.Create(
                    TabularErrorCodes.Key.Duplicate,
                    TabularErrorKind.Data,
                    "The source key occurs in several records.",
                    Location(members[rowIndex], key.Parts[0].Path),
                    related));

            rejected[members[rowIndex]] = true;
        }

        return true;
    }

    private TabularErrorLocation Location(
        int position,
        TabularPropertyPath? path
    ) => new()
    {
        RowNumber = _rows[position].RowNumber,
        RecordNumber = _rows[position].RecordNumber,
        SheetName = _sheetName,
        PropertyPath = path,
    };

    private readonly record struct RowSpot(
        long RowNumber,
        long RecordNumber
    );

    /// <summary>Compares rows by the typed values of all key columns.</summary>
    private sealed class KeyComparer : IEqualityComparer<int>
    {
        private readonly KeyColumn[] _columns;

        public KeyComparer(
            KeyColumn[] columns
        )
        {
            _columns = columns;
        }

        public bool Equals(
            int x,
            int y
        )
        {
            // WHY: Runs per key comparison; a query would capture both row positions in a closure.
            // ReSharper disable once LoopCanBeConvertedToQuery
            foreach (var column in _columns)
            {
                if (!column.Equal(x, y))
                {
                    return false;
                }
            }

            return true;
        }

        public int GetHashCode(
            int obj
        )
        {
            var hash = new HashCode();
            foreach (var column in _columns)
            {
                hash.Add(column.Hash(obj));
            }

            return hash.ToHashCode();
        }
    }
}
