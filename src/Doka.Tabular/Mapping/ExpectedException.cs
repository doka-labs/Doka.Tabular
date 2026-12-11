namespace Doka.Tabular;

internal sealed record ExpectedException(
    Type ExceptionType,
    TabularErrorCode Code
);
