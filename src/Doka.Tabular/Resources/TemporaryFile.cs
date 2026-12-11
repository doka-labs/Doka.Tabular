namespace Doka.Tabular;

internal sealed class TemporaryFile
{
    private readonly TemporaryFiles _owner;
    private long _accounted;
    private bool _deleted;

    public TemporaryFile(
        TemporaryFiles owner,
        string path,
        FileStream stream
    )
    {
        _owner = owner;
        Path = path;
        Stream = stream;
    }

    public string Path { get; }

    public FileStream Stream { get; }

    /// <summary>Accounts written bytes against the temporary budget.</summary>
    public void Account(
        long totalLength
    )
    {
        if (totalLength > _accounted)
        {
            _owner.Reserve(totalLength - _accounted);
            _accounted = totalLength;
        }
    }

    public bool TryDelete()
    {
        if (_deleted)
        {
            return true;
        }

        try
        {
            Stream.Dispose();
            File.Delete(Path);
            _deleted = true;
            _owner.Release(this, _accounted);

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// Hands the open file to a stream that outlives the call; the cleanup of the call no longer deletes it, the owning
    /// stream does on dispose.
    /// </summary>
    public void HandOver()
    {
        _owner.Release(this, _accounted);
        _accounted = 0;
    }

    /// <summary>Closes the stream and hands the file over, for example for a publication rename.</summary>
    public void Detach()
    {
        Stream.Dispose();
        _deleted = true;
        _owner.Release(this, _accounted);
    }
}
