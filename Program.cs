namespace CleanupByAge;

using System.Diagnostics;

public class Program
{
    public static int Main(string[] args)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        ParserResult<Options> result = Parser.Default.ParseArguments<Options>(args);
        if (result.Tag == ParserResultType.NotParsed)
        {
            // The parser has already written the help, version or error text.
            return result.Errors.All(e => e.StopsProcessing) ? 0 : 1;
        }

        Options options = result.Value;
        DateTime now = DateTime.UtcNow;
        int maxDays = (int)(now - DateTime.MinValue).TotalDays;
        if (options.Days < 0 || options.Days > maxDays)
        {
            Console.WriteLine($"ERROR - days must be between 0 and {maxDays}.");
            return 1;
        }

        string[] paths = options.Paths.SelectMany(SplitPaths).ToArray();
        if (paths.Length == 0)
        {
            Console.WriteLine("ERROR - no paths were provided.");
            return 1;
        }

        Cleaner cleaner = new(options, now.AddDays(-options.Days));
        if (options.MultiThread && paths.Length > 1)
        {
            Console.WriteLine($"Processing {paths.Length} paths in parallel...");
            Parallel.ForEach(paths, cleaner.Clean);
        }
        else
        {
            foreach (string path in paths)
            {
                cleaner.Clean(path);
            }
        }

        Console.WriteLine($"dircount {cleaner.DirectoryCount}, filecount {cleaner.FileCount}, space {BytesToString(cleaner.Length)}. {FormatElapsed(stopwatch.Elapsed)}");
        if (cleaner.ErrorCount > 0)
        {
            Console.WriteLine($"Errors: {cleaner.ErrorCount}");
            return 2;
        }

        return 0;
    }

    // A value that names an existing directory is used as is, so that names containing commas work.
    internal static string[] SplitPaths(string value)
    {
        return Directory.Exists(value) ? [value] : value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    internal static string FormatElapsed(TimeSpan elapsed)
    {
        return $"{(int)elapsed.TotalMinutes}m {elapsed.Seconds}s";
    }

    internal static string BytesToString(long byteCount)
    {
        string[] suf = { "B", "KB", "MB", "GB", "TB", "PB", "EB" };
        if (byteCount == 0)
        {
            return "0" + suf[0];
        }

        long bytes = Math.Abs(byteCount);
        int place = Convert.ToInt32(Math.Floor(Math.Log(bytes, 1024)));
        double num = Math.Round(bytes / Math.Pow(1024, place), 1);
        return (Math.Sign(byteCount) * num) + suf[place];
    }
}