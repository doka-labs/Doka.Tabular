using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Doka.Tabular.Samples.Journals;

/// <summary>Stands in for a connection lost during the commit: the server rolls back, the import cannot know it.</summary>
public sealed class LoseConnectionOnCommit : DbTransactionInterceptor
{
    public override async ValueTask<InterceptionResult> TransactionCommittingAsync(
        DbTransaction transaction,
        TransactionEventData eventData,
        InterceptionResult result,
        CancellationToken cancellationToken = default
    )
    {
        await transaction.Connection!.CloseAsync();

        throw new ConnectionLostException();
    }
}
