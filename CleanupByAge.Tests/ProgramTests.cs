namespace CleanupByAge.Tests;

using System.Globalization;

// Program.Main uses static state and the console, so keep every test that calls it in this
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

    private static string RunAndCaptureOutput(params string[] args)
    {
        TextWriter original = Console.Out;
        using StringWriter output = new ();
        try
        {
            Console.SetOut(output);
            Program.Main(args);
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
