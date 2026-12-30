namespace CleanupByAge.Tests;

public class OptionsTests
{
    [Fact]
    public void Defaults_AreApplied_WhenOnlyPathsProvided()
    {
        Options options = Parse("-p", "somepath");

        Assert.Equal(["somepath"], options.Paths);
        Assert.Equal(90, options.Days);
        Assert.False(options.DryRun);
        Assert.False(options.Verbose);
        Assert.False(options.MultiThread);
    }

    [Theory]
    [InlineData("-p", "a,b", "-d", "30", "-f", "-v", "-m")]
    [InlineData("--paths", "a,b", "--days", "30", "--dryrun", "--verbose", "--multithread")]
    public void ShortAndLongNames_AreParsed(params string[] args)
    {
        Options options = Parse(args);

        Assert.Equal(["a,b"], options.Paths);
        Assert.Equal(30, options.Days);
        Assert.True(options.DryRun);
        Assert.True(options.Verbose);
        Assert.True(options.MultiThread);
    }

    [Fact]
    public void SeparatePaths_AreParsed()
    {
        Options options = Parse("-p", "a", "b c", "-d", "30");

        Assert.Equal(["a", "b c"], options.Paths);
        Assert.Equal(30, options.Days);
    }

    [Fact]
    public void NonNumericDays_IsRejected()
    {
        using Parser parser = new(settings => settings.HelpWriter = null);

        ParserResult<Options> result = parser.ParseArguments<Options>(["-p", "somepath", "-d", "abc"]);

        Assert.Equal(ParserResultType.NotParsed, result.Tag);
    }

    private static Options Parse(params string[] args)
    {
        using Parser parser = new(settings => settings.HelpWriter = null);
        return Assert.IsType<Parsed<Options>>(parser.ParseArguments<Options>(args)).Value;
    }
}
