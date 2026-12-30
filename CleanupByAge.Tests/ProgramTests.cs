namespace CleanupByAge.Tests;

using System.Diagnostics;
using System.Globalization;

// Program.Main writes to the console, which some tests capture, so keep every test that calls it in this
// class: xUnit runs tests within a class sequentially.
public sealed class ProgramTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("CleanupByAge.Tests-").FullName;

    public void Dispose()
    {
        Directory.Delete(this.root, true);
    }

    [Theory]
    [InlineData(0, "0B")]
    [InlineData(1, "1B")]
    [InlineData(1023, "1023B")]
    [InlineData(1024, "1KB")]
    [InlineData(1536, "1.5KB")]
    [InlineData(1048576, "1MB")]
    [InlineData(1073741824, "1GB")]
    [InlineData(-2048, "-2KB")]
    public void BytesToString_FormatsWithSuffix(long bytes, string expected)
    {
        CultureInfo original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            Assert.Equal(expected, Program.BytesToString(bytes));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Theory]
    [InlineData(0, "0m 0s")]
    [InlineData(59.9, "0m 59s")]
    [InlineData(61, "1m 1s")]
    [InlineData(5400, "90m 0s")]
    public void FormatElapsed_UsesWholeMinutesAndSeconds(double seconds, string expected)
    {
        Assert.Equal(expected, Program.FormatElapsed(TimeSpan.FromSeconds(seconds)));
    }

    [Theory]
    [InlineData("{0},{1}")]
    [InlineData("{0}, {1}")]
    [InlineData(" {0} , {1} ,")]
    [InlineData("{0}", "{1}")]
    [InlineData("{0},", "{1}")]
    public void Main_AcceptsCommaOrSpaceSeparatedPaths(params string[] formats)
    {
        string first = this.CreateFile("first path/sub/old.txt", 100);
        string second = this.CreateFile("second/sub/old.txt", 100);
        string[] paths = [Path.Combine(this.root, "first path"), Path.Combine(this.root, "second")];

        Assert.Equal(0, Program.Main(["-p", .. formats.Select(f => string.Format(CultureInfo.InvariantCulture, f, paths)), "-d", "30"]));

        Assert.False(File.Exists(first));
        Assert.False(File.Exists(second));
    }

    [Fact]
    public void Main_AcceptsPathContainingComma()
    {
        string wanted = this.CreateFile("a,b/sub/old.txt", 100);
        string unrelated = this.CreateFile("a/sub/old.txt", 100);

        Assert.Equal(0, Program.Main(["-p", Path.Combine(this.root, "a,b"), "-d", "30"]));

        Assert.False(File.Exists(wanted));
        Assert.True(File.Exists(unrelated));
    }

    [Fact]
    public void Main_DeletesOnlyFilesOlderThanDays()
    {
        string oldFile = this.CreateFile("sub/old.txt", 31);
        string nestedOldFile = this.CreateFile("sub/nested/old.txt", 31);
        string newFile = this.CreateFile("sub/new.txt", 29);

        Program.Main(["-p", this.root, "-d", "30"]);

        Assert.False(File.Exists(oldFile));
        Assert.False(File.Exists(nestedOldFile));
        Assert.True(File.Exists(newFile));
    }

    [Fact]
    public void Main_UsesNinetyDaysByDefault()
    {
        string oldFile = this.CreateFile("sub/old.txt", 91);
        string newFile = this.CreateFile("sub/new.txt", 89);

        Program.Main(["-p", this.root]);

        Assert.False(File.Exists(oldFile));
        Assert.True(File.Exists(newFile));
    }

    [Fact]
    public void Main_DryRun_DeletesNothing()
    {
        string oldFile = this.CreateFile("sub/old.txt", 100);
        string emptyDirectory = Directory.CreateDirectory(Path.Combine(this.root, "sub", "empty")).FullName;

        Program.Main(["-p", this.root, "-d", "30", "--dryrun"]);

        Assert.True(File.Exists(oldFile));
        Assert.True(Directory.Exists(emptyDirectory));
    }

    [Fact]
    public void Main_RemovesDirectoriesLeftEmpty_ButKeepsTopLevelDirectories()
    {
        this.CreateFile("sub/nested/old.txt", 100);

        Program.Main(["-p", this.root, "-d", "30"]);

        Assert.False(Directory.Exists(Path.Combine(this.root, "sub", "nested")));
        Assert.True(Directory.Exists(Path.Combine(this.root, "sub")));
    }

    [Fact]
    public void Main_IgnoresFilesDirectlyInScanPath()
    {
        string rootFile = this.CreateFile("old.txt", 100);

        Program.Main(["-p", this.root, "-d", "30"]);

        Assert.True(File.Exists(rootFile));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Main_ProcessesAllPaths_EvenWhenOneIsMissing(bool multiThread)
    {
        string firstOld = this.CreateFile("first/sub/old.txt", 100);
        string secondOld = this.CreateFile("second/sub/old.txt", 100);
        string secondNew = this.CreateFile("second/sub/new.txt", 1);
        string paths = string.Join(',', new[] { "first", "missing", "second" }.Select(p => Path.Combine(this.root, p)));
        string[] args = ["-p", paths, "-d", "30"];

        Program.Main(multiThread ? [.. args, "-m"] : args);

        Assert.False(File.Exists(firstOld));
        Assert.False(File.Exists(secondOld));
        Assert.True(File.Exists(secondNew));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1, "-p")]
    [InlineData(1, "-p", ",")]
    [InlineData(1, "-p", "somepath", "-d", "abc")]
    [InlineData(0, "--help")]
    [InlineData(0, "--version")]
    public void Main_ReturnsExitCode_WhenThereIsNothingToRun(int expected, params string[] args)
    {
        Assert.Equal(expected, Program.Main(args));
    }

    [Fact]
    public void Main_MultiThread_ReportsAccurateTotals()
    {
        const int PathCount = 8;
        const int FilesPerPath = 250;
        string[] paths = Enumerable.Range(0, PathCount).Select(i => Path.Combine(this.root, $"path{i}")).ToArray();
        for (int i = 0; i < PathCount; i++)
        {
            Directory.CreateDirectory(Path.Combine(paths[i], "sub", "empty"));
            for (int j = 0; j < FilesPerPath; j++)
            {
                this.CreateFile($"path{i}/sub/{j}.txt", 100);
            }
        }

        // Every file is 7 bytes: 8 * 250 * 7 = 14000 bytes. Dry runs leave the files in place, so
        // repeat to give any race between the threads several chances to show up.
        string expected = $"dircount {PathCount}, filecount {PathCount * FilesPerPath}, space {Program.BytesToString(14000)}.";
        for (int run = 0; run < 20; run++)
        {
            Assert.Contains(expected, RunAndCaptureOutput("-p", string.Join(',', paths), "-d", "30", "-m", "-f"));
        }
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("2147483647")]
    public void Main_RejectsDaysOutOfRange(string days)
    {
        string newFile = this.CreateFile("sub/new.txt", 0);

        Assert.Equal(1, Program.Main(["-p", this.root, "-d", days]));

        Assert.True(File.Exists(newFile));
    }

    [Theory]
    [InlineData("scan/link")]
    [InlineData("scan/sub/link")]
    public void Main_DoesNotFollowOrRemoveDirectoryLinks(string link)
    {
        string outsideFile = this.CreateFile("outside/sub/old.txt", 100);
        string linkPath = Path.Combine(this.root, link);
        Directory.CreateDirectory(Path.GetDirectoryName(linkPath)!);
        CreateDirectoryLink(linkPath, Path.Combine(this.root, "outside"));

        Assert.Equal(0, Program.Main(["-p", Path.Combine(this.root, "scan"), "-d", "30"]));

        Assert.True(File.Exists(outsideFile));
        Assert.True(Directory.Exists(linkPath));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Main_ContinuesAfterFailedDelete_AndReportsIt(bool multiThread)
    {
        string blocked = this.CreateFile("path1/a/blocked/old.txt", 100);
        string sameTree = this.CreateFile("path1/a/other/old.txt", 100);
        string laterTree = this.CreateFile("path1/b/old.txt", 100);
        string laterPath = this.CreateFile("path2/a/old.txt", 100);
        string paths = $"{Path.Combine(this.root, "path1")},{Path.Combine(this.root, "path2")}";
        string[] args = ["-p", paths, "-d", "30"];
        int exitCode = 0;
        string output;

        SetDeletable(blocked, false);
        try
        {
            output = RunAndCaptureOutput(code => exitCode = code, multiThread ? [.. args, "-m"] : args);
        }
        finally
        {
            SetDeletable(blocked, true);
        }

        Assert.True(File.Exists(blocked));
        Assert.False(File.Exists(sameTree));
        Assert.False(File.Exists(laterTree));
        Assert.False(File.Exists(laterPath));
        Assert.Equal(2, exitCode);
        Assert.Contains("dircount 1, filecount 3, space 21B.", output);
        Assert.Contains("Errors: 1", output);
    }

    [Fact]
    public void Main_ReturnsFailure_WhenPathIsMissing()
    {
        Assert.Equal(2, Program.Main(["-p", Path.Combine(this.root, "missing")]));
    }

    [Fact]
    public void Main_RemovesNestedEmptyDirectoriesInOneRun()
    {
        this.CreateFile("sub/a/b/c/old.txt", 100);
        string[] args = ["-p", this.root, "-d", "30"];

        string dryRun = RunAndCaptureOutput([.. args, "-f"]);
        Assert.True(Directory.Exists(Path.Combine(this.root, "sub", "a", "b", "c")));
        string realRun = RunAndCaptureOutput(args);

        Assert.False(Directory.Exists(Path.Combine(this.root, "sub", "a")));
        Assert.True(Directory.Exists(Path.Combine(this.root, "sub")));
        Assert.Contains("dircount 3, filecount 1, space 7B.", dryRun);
        Assert.Contains("dircount 3, filecount 1, space 7B.", realRun);
    }

    private static void CreateDirectoryLink(string link, string target)
    {
        if (!OperatingSystem.IsWindows())
        {
            Directory.CreateSymbolicLink(link, target);
            return;
        }

        // Symbolic links need elevation on Windows; junctions do not.
        ProcessStartInfo startInfo = new("cmd.exe", $"/c mklink /J \"{Path.GetFullPath(link)}\" \"{Path.GetFullPath(target)}\"")
        {
            RedirectStandardOutput = true,
        };
        using Process process = Process.Start(startInfo)!;
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);
    }

    private static void SetDeletable(string file, bool deletable)
    {
        if (OperatingSystem.IsWindows())
        {
            File.SetAttributes(file, deletable ? FileAttributes.Normal : FileAttributes.ReadOnly);
            return;
        }

        // On Unix, deleting a file needs write access to its directory.
        UnixFileMode mode = UnixFileMode.UserRead | UnixFileMode.UserExecute;
        File.SetUnixFileMode(Path.GetDirectoryName(file)!, deletable ? mode | UnixFileMode.UserWrite : mode);
    }

    private static string RunAndCaptureOutput(params string[] args)
    {
        return RunAndCaptureOutput(_ => { }, args);
    }

    private static string RunAndCaptureOutput(Action<int> onExit, params string[] args)
    {
        TextWriter original = Console.Out;
        using StringWriter output = new();
        try
        {
            Console.SetOut(output);
            onExit(Program.Main(args));
        }
        finally
        {
            Console.SetOut(original);
        }

        return output.ToString();
    }

    private string CreateFile(string relativePath, int ageInDays)
    {
        string path = Path.Combine(this.root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "content");
        File.SetLastWriteTime(path, DateTime.Now.AddDays(-ageInDays));
        return path;
    }
}
