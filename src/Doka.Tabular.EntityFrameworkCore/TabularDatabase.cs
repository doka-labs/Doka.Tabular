namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>Entry point for database descriptions from which import targets are prepared.</summary>
[PublicAPI]
public static class TabularDatabase
{
    /// <summary>Describes a database through a context of the application; the context is used, never disposed.</summary>
    /// <typeparam name="TContext">The context type.</typeparam>
    /// <param name="context">
    /// The context; during a call it is reserved for that import, so another call on the same context instance fails
    /// with a configuration error, through whichever description it is passed.
    /// </param>
    /// <returns>The description.</returns>
    public static TabularDatabase<TContext> ForContext<TContext>(
        TContext context
    )
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(context);

        return new TabularDatabase<TContext>(context, null);
    }

    /// <summary>Describes a database through a factory; every call creates its own context and disposes it.</summary>
    /// <typeparam name="TContext">The context type.</typeparam>
    /// <param name="factory">The context factory.</param>
    /// <returns>The description.</returns>
    public static TabularDatabase<TContext> ForFactory<TContext>(
        IDbContextFactory<TContext> factory
    )
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(factory);

        return new TabularDatabase<TContext>(
            null,
            async token => await factory
                .CreateDbContextAsync(token)
                .ConfigureAwait(false));
    }

    /// <summary>Describes a database through a function; every call creates its own context and disposes it.</summary>
    /// <typeparam name="TContext">The context type.</typeparam>
    /// <param name="factory">Creates a fresh context per call; Tabular disposes it.</param>
    /// <returns>The description.</returns>
    public static TabularDatabase<TContext> ForFactory<TContext>(
        Func<CancellationToken, Task<TContext>> factory
    )
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(factory);

        return new TabularDatabase<TContext>(
            null,
            async token => await factory(token)
                .ConfigureAwait(false));
    }
}
