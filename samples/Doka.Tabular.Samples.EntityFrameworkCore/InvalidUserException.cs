namespace Doka.Tabular.Samples.EntityFrameworkCore;

public sealed class InvalidUserException : Exception
{
    public InvalidUserException(
        string message
    ) : base(message) { }
}
