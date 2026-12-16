namespace CliExampleWithFactory;

/// <summary>
/// Records when the container that owns it is disposed, so tests can verify that
/// the CLI releases a host created through <see cref="SwaggerHostFactory"/>.
/// </summary>
public sealed class DisposalProbe : IDisposable
{
    private static int created;
    private static int disposed;
    private static int hostsDisposed;

    public DisposalProbe() => Interlocked.Increment(ref created);

    public static int Created => Volatile.Read(ref created);

    public static int Disposed => Volatile.Read(ref disposed);

    public static int HostsDisposed => Volatile.Read(ref hostsDisposed);

    internal static void RecordHostDisposal() => Interlocked.Increment(ref hostsDisposed);

    public static void Reset()
    {
        Volatile.Write(ref created, 0);
        Volatile.Write(ref disposed, 0);
        Volatile.Write(ref hostsDisposed, 0);
    }

    public void Dispose() => Interlocked.Increment(ref disposed);
}
