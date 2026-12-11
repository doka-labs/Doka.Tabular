using System.Data.Common;

namespace Doka.Tabular.Samples.Journals;

public sealed class ConnectionLostException : DbException
{
    public ConnectionLostException() : base("The connection was lost during the commit.") { }
}
