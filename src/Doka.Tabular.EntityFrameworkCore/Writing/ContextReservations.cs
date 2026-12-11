using System.Runtime.CompilerServices;

namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>
/// Reserves a context instance for one import call at a time. The reservation belongs to the instance, not to a
/// database description, so every description that hands out the same context sees it; it is safe for concurrent use.
/// </summary>
internal static class ContextReservations
{
    // WHY: A weak table does not keep a context of the application alive, and its TryAdd and Remove are atomic,
    // so two calls that reserve the same instance concurrently cannot both succeed.
    private static readonly ConditionalWeakTable<DbContext, object> s_reserved = [];

    private static readonly object s_marker = new();

    /// <summary>Reserves the context; returns <see langword="false" /> while another call holds it.</summary>
    /// <param name="context">The context.</param>
    /// <returns>Whether the reservation was taken.</returns>
    public static bool TryReserve(
        DbContext context
    ) => s_reserved.TryAdd(context, s_marker);

    /// <summary>Returns a reservation taken with <see cref="TryReserve" />.</summary>
    /// <param name="context">The reserved context.</param>
    public static void Release(
        DbContext context
    ) => s_reserved.Remove(context);
}
