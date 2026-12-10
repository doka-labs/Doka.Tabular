namespace Doka.Tabular;

/// <summary>Owns the temporary files of one call and enforces the temporary-bytes budget.</summary>
internal sealed class TemporaryFiles
{
    private readonly List<TemporaryFile> _files = [];
    private readonly ResourceLimits _limits;
    private long _reserved;

    public TemporaryFiles(
        ResourceLimits limits
    )
    {
        _limits = limits;
    }

    public TemporaryFile Create(
        string? directory = null
    )
    {
        var folder = directory ?? _limits.TemporaryDirectory;
        for (var attempt = 0;; attempt++)
        {
            var path = Path.Combine(folder, $"doka-tabular-{Guid.NewGuid():N}.tmp");
            try
            {
                var stream = new FileStream(
                    path,
                    FileMode.CreateNew,
                    FileAccess.ReadWrite,
                    FileShare.None,
                    81920,
                    FileOptions.Asynchronous);

                var file = new TemporaryFile(this, path, stream);
                lock (_files)
                {
                    _files.Add(file);
                }

                return file;
            }
            catch (IOException) when (attempt < 3 && File.Exists(path))
            {
                // A name collision is retried with a new random name.
            }
            catch (Exception exception) when (exception is IOException
                or UnauthorizedAccessException
                or ArgumentException
                or NotSupportedException)
            {
                // WHY: An invalid temporary directory is reported like a missing one instead of escaping.
                throw TabularResourceException.Io("A temporary file could not be created.");
            }
        }
    }

    public void Reserve(
        long bytes
    )
    {
        lock (_files)
        {
            if (_limits.MaxTemporaryBytes is { } maximum
                && _reserved + bytes > maximum)
            {
                throw TabularResourceException.Limit("temporary bytes", maximum);
            }

            _reserved += bytes;
        }
    }

    public void Release(
        TemporaryFile file,
        long bytes
    )
    {
        lock (_files)
        {
            _reserved -= bytes;
            _files.Remove(file);
        }
    }

    /// <summary>Deletes every remaining own file; returns whether all deletions succeeded.</summary>
    public bool CleanupAll()
    {
        List<TemporaryFile> remaining;
        lock (_files)
        {
            remaining = [.. _files];
        }

        var ok = true;

        // WHY: Every file is deleted even after a failed delete; the loop must not stop at the first failure.
        // ReSharper disable once ForCanBeConvertedToForeach
        // ReSharper disable once LoopCanBeConvertedToQuery
        for (var fileIndex = 0; fileIndex < remaining.Count; fileIndex++)
        {
            var file = remaining[fileIndex];
            ok &= file.TryDelete();
        }

        return ok;
    }
}
