using CliExampleWithFactory;
using Xunit;

namespace Swashbuckle.AspNetCore.Cli.Test;

public static class HostDisposalTests
{
    [Fact]
    public static async Task List_Disposes_Host_Created_By_SwaggerHostFactory()
    {
        var outputPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".txt");
        DisposalProbe.Reset();

        try
        {
            var exitCode = await Program.Main(
            [
                "_list",
                "--output",
                outputPath,
                typeof(SwaggerHostFactory).Assembly.Location
            ]);

            Assert.Equal(0, exitCode);
            Assert.Equal(1, DisposalProbe.Created);
            Assert.Equal(1, DisposalProbe.Disposed);
            Assert.Equal(1, DisposalProbe.HostsDisposed);
        }
        finally
        {
            File.Delete(outputPath);
        }
    }

    [Fact]
    public static async Task ToFile_Disposes_Host_Created_By_SwaggerHostFactory()
    {
        var outputPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json");
        DisposalProbe.Reset();

        try
        {
            var exitCode = await Program.Main(
            [
                "_tofile",
                "--output",
                outputPath,
                typeof(SwaggerHostFactory).Assembly.Location,
                "v1"
            ]);

            Assert.Equal(0, exitCode);
            Assert.Equal(1, DisposalProbe.Created);
            Assert.Equal(1, DisposalProbe.Disposed);
            Assert.Equal(1, DisposalProbe.HostsDisposed);
        }
        finally
        {
            File.Delete(outputPath);
        }
    }
}
