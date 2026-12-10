using System.Reflection;

namespace Doka.Tabular;

internal sealed partial class ExportPlan<TSource>
{
    /// <summary>
    /// The rules over several fields that run on export and whose fields are all selected in their own role; a member is
    /// selected when a selected column of the same role lies at or below its path.
    /// </summary>
    private static ExportRule[] ExportRules(
        List<ExportColumn> columns,
        ExportRole[] roles,
        List<RoleRule> rules
    )
    {
        List<(ExportRole Role, string Path)> selected = [];

        // WHY: Lists are read by index throughout Tabular; foreach is kept for arrays, spans, and sequences.
        // ReSharper disable once ForCanBeConvertedToForeach
        for (var position = 0; position < columns.Count; position++)
        {
            if (columns[position] is { IsGap: false, Role: { } role, Field: { } field })
            {
                selected.Add((role, field.Path.Value));
            }
        }

        List<ExportRule> result = [];

        // WHY: Lists are read by index throughout Tabular; foreach is kept for arrays, spans, and sequences.
        // ReSharper disable once ForCanBeConvertedToForeach
        for (var ruleIndex = 0; ruleIndex < rules.Count; ruleIndex++)
        {
            var (role, prefix, rule) = rules[ruleIndex];
            if (rule.AlsoOnExport
                && rule.Members.All(member => IsSelected(selected, role, PathOf(prefix, member.Property))))
            {
                // WHY: The error names the first member with its full path and the key of its first column, so two
                // embeddings of the same nested map stay apart.
                var first = PathOf(prefix, rule.Members[0].Property);
                var column = FirstColumn(columns, role, first);
                result.Add(
                    new ExportRule(
                        Array.IndexOf(roles, role),
                        rule,
                        rule
                            .Members
                            .Select(member => member.Kind.CreateReader([.. prefix, member.Property]))
                            .ToArray(),

                        // ReSharper disable once UseCollectionExpression
                        rule
                            .Members
                            .Select(member => member.Kind.CreateSlot())
                            .ToArray(),
                        column?.Path ?? TabularPropertyPath.Of(first),
                        column?.Key));
            }
        }

        // WHY: Fluent materialization stays explicit as ToArray or ToList instead of a spread.
        // ReSharper disable once UseCollectionExpression
        return result.ToArray();
    }

    /// <summary>The field of the first selected column of a member path in a role.</summary>
    private static FlatField? FirstColumn(
        List<ExportColumn> columns,
        ExportRole role,
        string path
    )
    {
        // WHY: Lists are read by index throughout Tabular; foreach is kept for arrays, spans, and sequences.
        // ReSharper disable once ForCanBeConvertedToForeach
        for (var position = 0; position < columns.Count; position++)
        {
            if (columns[position] is { IsGap: false, Role: { } columnRole, Field: { } field }
                && ReferenceEquals(columnRole, role)
                && (field.Path.Value == path || field.Path.Value.StartsWith(path + ".", StringComparison.Ordinal)))
            {
                return field;
            }
        }

        return null;
    }

    private static bool IsSelected(
        List<(ExportRole Role, string Path)> selected,
        ExportRole role,
        string path
    )
    {
        // WHY: Lists are read by index throughout Tabular; foreach is kept for arrays, spans, and sequences.
        // ReSharper disable once ForCanBeConvertedToForeach
        for (var index = 0; index < selected.Count; index++)
        {
            var (selectedRole, selectedPath) = selected[index];
            if (ReferenceEquals(selectedRole, role)
                && (selectedPath == path || selectedPath.StartsWith(path + ".", StringComparison.Ordinal)))
            {
                return true;
            }
        }

        return false;
    }

    private static string PathOf(
        IReadOnlyList<PropertyInfo> prefix,
        PropertyInfo property
    ) => prefix.Count == 0
        ? property.Name
        : string.Join('.', prefix.Select(part => part.Name)) + "." + property.Name;

    private static void Collect(
        MapNode node,
        IReadOnlyList<PropertyInfo> prefix,
        Dictionary<FlatField, FieldPath> access,
        List<RoleRule> rules,
        ExportRole role
    )
    {
        foreach (var member in node.Members)
        {
            IReadOnlyList<PropertyInfo> path = [.. prefix, member.Member.Property];
            switch (member)
            {
                case ColumnNode column:
                    access[column.Field] = new FieldPath(path, column.Column, null, 0);
                    break;
                case ComposeNode compose:
                    for (var index = 0; index < compose.Parts.Count; index++)
                    {
                        access[compose.Parts[index]] = new FieldPath(path, compose.Compose, compose.Compose, index);
                    }

                    break;
                case NestedNode nested:
                    Collect(nested.Node, path, access, rules, role);
                    break;
            }
        }

        // WHY: The rules of a nested map belong to it at every depth; the prefix leads from the role to its members.
        // ReSharper disable once ForCanBeConvertedToForeach
        // ReSharper disable once LoopCanBeConvertedToQuery
        for (var ruleIndex = 0; ruleIndex < node.Model.Rules.Count; ruleIndex++)
        {
            rules.Add(new RoleRule(role, prefix, node.Model.Rules[ruleIndex]));
        }
    }

    /// <summary>A rule over several fields with its role and the property path from the role to its map.</summary>
    private sealed record RoleRule(
        ExportRole Role,
        IReadOnlyList<PropertyInfo> Prefix,
        CrossRule Rule
    );

    /// <summary>The property path of an exported field and the member it belongs to.</summary>
    private sealed record FieldPath(
        IReadOnlyList<PropertyInfo> Path,
        MapMember Member,
        ComposeMember? Compose,
        int PartIndex
    );
}
