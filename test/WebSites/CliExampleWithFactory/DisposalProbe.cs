namespace CliExampleWithFactory;

/// <summary>
/// Records when the container that owns it is disposed, so tests can verify that
/// the CLI releases a host created through <see cref="SwaggerHostFactory"/>.
/// </summary>
public sealed class DisposalProbe : IDisposable
{
    private static int s_created;
    private static int s_disposed;

    public DisposalProbe() => Interlocked.Increment(ref s_created);

    public static int Created => Volatile.Read(ref s_created);

    public static int Disposed => Volatile.Read(ref s_disposed);

    public static void Reset()
    {
        Volatile.Write(ref s_created, 0);
        Volatile.Write(ref s_disposed, 0);
    }

    public void Dispose() => Interlocked.Increment(ref s_disposed);
}
