namespace Doka.Tabular.Samples.Sftp;

/// <summary>The application's SFTP service; its streams are forward-only, like real SFTP streams.</summary>
public interface ISftpService
{
    IReadOnlyCollection<string> Files { get; }

    Task<Stream> OpenReadAsync(
        string path,
        CancellationToken cancellationToken
    );

    Task<Stream> OpenWriteAsync(
        string path,
        CancellationToken cancellationToken
    );

    Task UploadAsync(
        string path,
        Stream content,
        CancellationToken cancellationToken
    );

    Task MoveAsync(
        string path,
        string target,
        CancellationToken cancellationToken
    );
}
