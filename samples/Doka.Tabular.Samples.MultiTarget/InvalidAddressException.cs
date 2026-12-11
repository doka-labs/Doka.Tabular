namespace Doka.Tabular.Samples.MultiTarget;

public sealed class InvalidAddressException : Exception
{
    public InvalidAddressException(
        string message
    ) : base(message) { }
}
