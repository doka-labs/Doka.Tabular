// WHY: Linked sources compile in projects with different global usings, so they import what they use; in a
// project with matching global usings these directives look redundant, which the cleanup must not act on.
// ReSharper disable RedundantUsingDirective

#pragma warning disable IDE0005
using System;
using System.Collections.Generic;

namespace Doka.Tabular.Samples;

/// <summary>The MariaDB and MySQL servers of <c>docker/compose.yml</c> that the samples can use.</summary>
internal static class ComposeServers
{
    // WHY: The defaults of docker/compose.yml; the same variables override them there and here.
    public static Dictionary<string, int> Ports { get; } = new(StringComparer.Ordinal)
    {
        ["mariadb1011"] = 34011,
        ["mariadb114"] = 34014,
        ["mariadb118"] = 34018,
        ["mariadb123"] = 34023,
        ["mysql84"] = 34084,
        ["mysql97"] = 34097,
    };
}
