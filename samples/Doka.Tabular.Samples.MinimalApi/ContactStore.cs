using System.Runtime.CompilerServices;

namespace Doka.Tabular.Samples.MinimalApi;

/// <summary>The application's contact store; an asynchronous sequence is enumerated once without loading everything first.</summary>
public sealed class ContactStore
{
    private readonly List<Contact> _contacts =
    [
        new(1, "ada@example.org", "Ada", "Lovelace", new DateOnly(2024, 4, 1)),
        new(2, "grace@example.org", "Grace", "Hopper", new DateOnly(2024, 5, 15)),
    ];

    public async IAsyncEnumerable<Contact> ReadAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken
    )
    {
        foreach (var contact in _contacts.ToList())
        {
            cancellationToken.ThrowIfCancellationRequested();
            await Task.Yield();

            yield return contact;
        }
    }

    public void AddRange(
        IEnumerable<Contact> contacts
    ) => _contacts.AddRange(contacts);
}
