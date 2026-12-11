namespace Doka.Tabular.Tests.Infrastructure;

/// <summary>The system clock that counts how often a timestamp was read, to show which clock a call used.</summary>
internal sealed class CountingTimeProvider : TimeProvider
{
    public int Timestamps { get; private set; }

    public override long GetTimestamp()
    {
        Timestamps++;

        return base.GetTimestamp();
    }
}
