namespace CleanupByAge;

// Removes old files, and the directories left empty, below a set of paths. Clean may be called
// from several threads at once.
internal sealed class Cleaner
{
    private readonly Options options;
    private readonly DateTime cutoffUtc;
    private int directoryCount;
    private int fileCount;
    private int errorCount;
    private long length;

    public Cleaner(Options options, DateTime cutoffUtc)
    {
        this.options = options;
        this.cutoffUtc = cutoffUtc;
    }

    public int DirectoryCount => this.directoryCount;

    public int FileCount => this.fileCount;

    public int ErrorCount => this.errorCount;

    public long Length => this.length;

    // Cleans each directory in scanPath. Those directories, and files directly in scanPath, are kept.
    public void Clean(string scanPath)
    {
        try
        {
            foreach (DirectoryInfo directory in new DirectoryInfo(scanPath).GetDirectories())
            {
                if (IsLink(directory))
                {
                    Console.WriteLine($"Skipping link - {directory.FullName}");
                    continue;
                }

                Console.WriteLine(!this.options.DryRun ? $"Scanning - {directory.FullName}" : $"Scanning - {directory.FullName} - DRY RUN");
                this.CleanDirectory(directory);
            }
        }
        catch (Exception ex)
        {
            this.ReportError(scanPath, ex);
        }
    }

    // Junctions and symbolic links have a target. Other reparse points, such as OneDrive folders, do not.
    private static bool IsLink(DirectoryInfo directory)
    {
        return directory.Attributes.HasFlag(FileAttributes.ReparsePoint) && directory.LinkTarget != null;
    }

    // Returns whether the directory is now empty or, for a dry run, would be.
    private bool CleanDirectory(DirectoryInfo directory)
    {
        bool isEmpty = true;
        try
        {
            foreach (FileSystemInfo entry in directory.GetFileSystemInfos())
            {
                bool removed = entry is DirectoryInfo child ? this.TryRemoveDirectory(child) : this.TryRemoveFile((FileInfo)entry);
                isEmpty &= removed;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            this.ReportError(directory.FullName, ex);
            return false;
        }

        return isEmpty;
    }

    private bool TryRemoveDirectory(DirectoryInfo directory)
    {
        try
        {
            if (IsLink(directory))
            {
                Console.WriteLine($"Skipping link - {directory.FullName}");
                return false;
            }

            if (!this.CleanDirectory(directory))
            {
                return false;
            }

            if (!this.options.DryRun)
            {
                directory.Delete(false);
            }

            Console.WriteLine($"{Interlocked.Increment(ref this.directoryCount)} {directory.FullName}");
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            this.ReportError(directory.FullName, ex);
            return false;
        }
    }

    private bool TryRemoveFile(FileInfo file)
    {
        try
        {
            if (file.LastWriteTimeUtc >= this.cutoffUtc)
            {
                return false;
            }

            // The listing can be out of date for a file that is being written, so check again before deleting.
            file.Refresh();
            if (!file.Exists)
            {
                return true;
            }

            if (file.LastWriteTimeUtc >= this.cutoffUtc)
            {
                return false;
            }

            // Read these first because deleting the file clears them.
            long fileLength = file.Length;
            DateTime lastWriteTime = file.LastWriteTime;
            if (!this.options.DryRun)
            {
                file.Delete();
            }

            Interlocked.Add(ref this.length, fileLength);
            int fileNumber = Interlocked.Increment(ref this.fileCount);
            if (this.options.Verbose)
            {
                Console.WriteLine($"{fileNumber} {file.FullName} {lastWriteTime} {Program.BytesToString(fileLength)}");
            }

            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            this.ReportError(file.FullName, ex);
            return false;
        }
    }

    private void ReportError(string path, Exception ex)
    {
        Interlocked.Increment(ref this.errorCount);
        Console.WriteLine($"ERROR - {path} - {ex.Message}");
    }
}