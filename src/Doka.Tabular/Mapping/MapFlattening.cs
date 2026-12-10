namespace Doka.Tabular;

internal static class MapFlattening
{
    public static MapNode Flatten(
        MapModel model,
        TabularPropertyPath? path,
        EmbeddingContext context,
        List<FlatField> fields
    )
    {
        List<NodeMember> members = [];

        // WHY: Indexed access reads the list without an enumerator through the interface.
        // ReSharper disable once ForCanBeConvertedToForeach
        for (var memberIndex = 0; memberIndex < model.Members.Count; memberIndex++)
        {
            var member = model.Members[memberIndex];
            var memberPath = path is null
                ? TabularPropertyPath.Of(member.Name)
                : path.Append(member.Name);

            switch (member)
            {
                case ColumnMember column:
                    members.Add(
                        new ColumnNode(
                            column,
                            Leaf(
                                fields,
                                memberPath,
                                member.Name,
                                column.Key,
                                column.Index,
                                column.Settings,
                                column.Codec,
                                context)));

                    break;
                case ComposeMember compose:
                    var parts = compose
                        .Parts
                        .Select(part => Leaf(
                            fields,
                            memberPath,
                            part.Key.Value,
                            part.Key,
                            part.Index,
                            part.Settings,
                            part.Codec,
                            context))
                        .ToList();

                    members.Add(new ComposeNode(compose, parts));
                    break;
                case NestedMember nested:
                    var inner = context.Enter(nested.Embedding, member.Name);
                    members.Add(new NestedNode(nested, Flatten(nested.Map, memberPath, inner, fields)));
                    break;
            }
        }

        return new MapNode(model, path, members);
    }

    private static FlatField Leaf(
        List<FlatField> fields,
        TabularPropertyPath path,
        string localName,
        ColumnKey key,
        int declaredIndex,
        FieldSettings settings,
        FieldCodec codec,
        EmbeddingContext context
    )
    {
        ColumnKey? keyOverride = null;
        string? headerOverride = null;
        foreach (var (relativePath, embedding) in context.Overrides)
        {
            var fieldPath = EmbeddingContext.Join(relativePath, localName);
            if (embedding.ExportKeys.TryGetValue(fieldPath, out var exportKey))
            {
                keyOverride = exportKey;
            }

            if (embedding.Headers.TryGetValue(fieldPath, out var header))
            {
                headerOverride = header;
            }
        }

        var effectiveKey = keyOverride
            ?? context
                .KeyPrefixes
                .Reverse()
                .Aggregate(key, (current, prefix) => ColumnKey.Combine(prefix, current));

        var direction = (context.ImportOnly, settings.Direction) switch
        {
            (false, var declared) => declared,
            (true, FieldDirection.ExportOnly) => FieldDirection.None,
            (true, FieldDirection.Both or FieldDirection.ImportOnly or FieldDirection.None) =>
                FieldDirection.ImportOnly,
            (true, var undefined) => throw new UnreachableException($"The field direction {undefined} is not defined."),
        };

        var flat = new FlatField(
            path,
            effectiveKey,
            context.Offset + declaredIndex,
            settings,
            codec,
            direction,
            new HeaderSpec(headerOverride, context.HeaderPrefixes, settings.Header, settings.HeaderTranslationKey));

        fields.Add(flat);

        return flat;
    }
}
