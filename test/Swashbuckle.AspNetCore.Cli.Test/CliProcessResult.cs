namespace Swashbuckle.AspNetCore.Cli.Test;

internal sealed class CliProcessResult
{
    public required int ExitCode { get; init; }

    public required string StandardOutput { get; init; }

    public required string StandardError { get; init; }
}
