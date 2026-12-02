using Xunit;

namespace Swashbuckle.AspNetCore.Cli.Test;

public static class CommandRunnerTests
{
    [Fact]
    public static async Task Run_ParsesArgumentsAndExecutesCommands_AccordingToConfiguredMetadata()
    {
        var receivedValues = new List<string>();
        var subject = new CommandRunner("test", "a test", new StringWriter());
        subject.SubCommand("cmd1", "", c => {
            c.Option("--opt1", "");
            c.Option("--opt2", "", true);
            c.Argument("arg1", "");
            c.OnRun((namedArgs) =>
            {
                receivedValues.Add(namedArgs["--opt1"]);
                receivedValues.Add(namedArgs["--opt2"]);
                receivedValues.Add(namedArgs["arg1"]);
                return Task.FromResult(2);
            });
        });
        subject.SubCommand("cmd2", "", c => {
            c.Option("--opt1", "");
            c.Option("--opt2", "", true);
            c.Argument("arg1", "");
            c.OnRun((namedArgs) =>
            {
                receivedValues.Add(namedArgs["--opt1"]);
                receivedValues.Add(namedArgs["--opt2"]);
                receivedValues.Add(namedArgs["arg1"]);
                return Task.FromResult(3);
            });
        });

        var cmd1ExitCode = await subject.RunAsync(["cmd1", "--opt1", "foo", "--opt2", "bar"]);
        var cmd2ExitCode = await subject.RunAsync(["cmd2", "--opt1", "blah", "--opt2", "dblah"]);

        Assert.Equal(2, cmd1ExitCode);
        Assert.Equal(3, cmd2ExitCode);
        Assert.Equal(["foo", null, "bar", "blah", null, "dblah"], [.. receivedValues]);
    }

    [Fact]
    public static async Task Run_PrintsAvailableCommands_WhenUnexpectedCommandIsProvided()
    {
        var output = new StringWriter();
        var subject = new CommandRunner("test", "a test", output);
        subject.SubCommand("cmd", "does something", c => {
        });

        var exitCode = await subject.RunAsync(["foo"]);

        Assert.Equal(1, exitCode);
        Assert.StartsWith("a test", output.ToString());
        Assert.Contains("Commands:", output.ToString());
        Assert.Contains("cmd:  does something", output.ToString());
    }

    [Fact]
    public static async Task Run_PrintsAvailableCommands_WhenHelpOptionIsProvided()
    {
        var output = new StringWriter();
        var subject = new CommandRunner("test", "a test", output);
        subject.SubCommand("cmd", "does something", c => {
        });

        var exitCode = await subject.RunAsync(["--help"]);

        Assert.Equal(1, exitCode);
        Assert.StartsWith("a test", output.ToString());
        Assert.Contains("Commands:", output.ToString());
        Assert.Contains("cmd:  does something", output.ToString());
    }

    [Theory]
    [InlineData(new[] { "--opt1" }, new string[0], new[] { "cmd", "--opt2", "foo" }, true)]
    [InlineData(new[] { "--opt1" }, new string[0], new[] { "cmd", "--opt1" }, true)]
    [InlineData(new[] { "--opt1" }, new string[0], new[] { "cmd", "--opt1", "--opt2" }, true)]
    [InlineData(new[] { "--opt1" }, new string[0], new[] { "cmd", "--opt1", "foo" }, false)]
    [InlineData(new string[0], new[] { "arg1" }, new[] { "cmd" }, true)]
    [InlineData(new string[0], new[] { "arg1" }, new[] { "cmd", "--opt1" }, true)]
    [InlineData(new string[0], new[] { "arg1" }, new[] { "cmd", "foo", "bar" }, true)]
    [InlineData(new string[0], new[] { "arg1" }, new[] { "cmd", "foo" }, false)]
    public static async Task Run_PrintsCommandUsage_WhenUnexpectedArgumentsAreProvided(
        string[] optionNames,
        string[] argNames,
        string[] providedArgs,
        bool shouldPrintUsage)
    {
        var output = new StringWriter();
        var subject = new CommandRunner("test", "a test", output);
        subject.SubCommand("cmd", "a command", c =>
        {
            foreach (var name in optionNames)
                c.Option(name, "");
            foreach (var name in argNames)
                c.Argument(name, "");
        });

        await subject.RunAsync(providedArgs);

        if (shouldPrintUsage)
            Assert.StartsWith("Usage: test cmd", output.ToString());
        else
            Assert.Empty(output.ToString());
    }

    [Fact]
    public static async Task Run_MarksRequiredOptions_InUsageOutput()
    {
        var output = new StringWriter();
        var subject = new CommandRunner("test", "a test", output);
        subject.SubCommand("verify", "verify command", c =>
        {
            c.Argument("target", "target argument");
            c.RequiredOption("--input", "input file path");
            c.Option("--yaml", "yaml output", isFlag: true);
            c.UsageErrorExitCode = 2;
        });

        var exitCode = await subject.RunAsync(["verify", "app.dll"]);

        var usage = output.ToString();
        Assert.Equal(2, exitCode);
        Assert.Contains("Usage: test verify --input <value> [options] [target]", usage, StringComparison.Ordinal);
        Assert.Contains("  --input:  input file path (required)", usage, StringComparison.Ordinal);
        Assert.Contains("  --yaml:  yaml output", usage, StringComparison.Ordinal);
        Assert.DoesNotContain("--yaml:  yaml output (required)", usage, StringComparison.Ordinal);
    }

    [Fact]
    public static async Task Run_ReturnsDefaultUsageErrorExitCode_UnlessOverridden()
    {
        var subject = new CommandRunner("test", "a test", new StringWriter());
        subject.SubCommand("tofile", "default usage exit code", c =>
        {
            c.Argument("target", "target argument");
        });
        subject.SubCommand("verify", "custom usage exit code", c =>
        {
            c.Argument("target", "target argument");
            c.UsageErrorExitCode = 2;
        });

        Assert.Equal(1, await subject.RunAsync(["tofile"]));
        Assert.Equal(2, await subject.RunAsync(["verify"]));
    }

    [Fact]
    public static void Option_ThrowsArgumentException_WhenNameDoesNotStartWithDoubleDash()
    {
        var subject = new CommandRunner("test", "a test", new StringWriter());

        Assert.Throws<ArgumentException>(() => subject.Option("input", "invalid option"));
        Assert.Throws<ArgumentException>(() => subject.RequiredOption("input", "invalid required option"));
    }
}
