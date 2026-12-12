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

    /// <summary>
    /// Creates a plain file that becomes the output of an export by a rename, in the directory of the target or else
    /// the temporary directory; the file takes the default rights like the published file.
    /// </summary>
    public TemporaryFile Create(
        string? directory = null
    ) => Create(
        directory ?? _limits.TemporaryDirectory,
        path => new FileStream(
            path,
            FileMode.CreateNew,
            FileAccess.ReadWrite,
            FileShare.None,
            81920,
            FileOptions.Asynchronous));

    /// <summary>
    /// Creates a buffer file in the temporary directory that only the owner can open, whose content is encrypted with a
    /// key held only in memory, and that the operating system deletes when it is closed.
    /// </summary>
    public TemporaryFile CreateProtected() => Create(
        _limits.TemporaryDirectory,
        path => new ProtectedFileStream(new FileStream(path, ProtectedOptions())));

    private static FileStreamOptions ProtectedOptions()
    {
        var options = new FileStreamOptions
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.ReadWrite,
            Share = FileShare.None,

            // WHY: The protected stream reads and writes at explicit offsets of the handle, so a FileStream buffer
            // would only hold stale bytes.
            BufferSize = 0,
            Options = FileOptions.Asynchronous | FileOptions.DeleteOnClose,
        };

        if (!OperatingSystem.IsWindows())
        {
            // WHY: The mode applies when the file is created, so no other user can open it in between; the umask
            // can only remove bits from it.
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        return options;
    }

    private TemporaryFile Create(
        string folder,
        Func<string, Stream> open
    )
    {
        for (var attempt = 0;; attempt++)
        {
            var path = Path.Combine(folder, $"doka-tabular-{Guid.NewGuid():N}.tmp");
            try
            {
                var stream = open(path);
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
