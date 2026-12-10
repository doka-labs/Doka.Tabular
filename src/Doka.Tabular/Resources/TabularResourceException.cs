namespace Doka.Tabular;

/// <summary>Thrown inside the pipeline when a limit or an I/O step fails; converted to a technical error.</summary>
internal sealed class TabularResourceException : Exception
{
    private TabularResourceException(
        TabularError error
    ) : base(error.Message)
    {
        Error = error;
    }

    public TabularError Error { get; }

    public static TabularResourceException Limit(
        string resource,
        long limit
    ) => new(
        TabularError.Create(
            TabularErrorCodes.Resource.LimitExceeded,
            TabularErrorKind.Technical,
            $"The limit for {resource} ({limit.ToString(CultureInfo.InvariantCulture)}) was reached."));

    public static TabularResourceException Io(
        string message
    ) => new(TabularError.Create(TabularErrorCodes.Io.Failed, TabularErrorKind.Technical, message));
}
