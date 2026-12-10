// WHY: Linked sources compile in projects with different global usings, so they import what they use; in a
// project with matching global usings these directives look redundant, which the cleanup must not act on.
// ReSharper disable RedundantUsingDirective

#pragma warning disable IDE0005
using System;
using Microsoft.EntityFrameworkCore;

namespace Doka.Tabular.Samples;

/// <summary>Context factory over fixed options.</summary>
internal sealed class SampleContextFactory<TContext> : IDbContextFactory<TContext>
    where TContext : DbContext
{
    private readonly Func<DbContextOptions<TContext>, TContext> _create;
    private readonly DbContextOptions<TContext> _options;

    public SampleContextFactory(
        DbContextOptions<TContext> options,
        Func<DbContextOptions<TContext>, TContext> create
    )
    {
        _options = options;
        _create = create;
    }

    public TContext CreateDbContext() => _create(_options);
}
