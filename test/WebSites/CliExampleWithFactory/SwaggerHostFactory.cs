namespace CliExampleWithFactory;

public class SwaggerHostFactory
{
    public static IHost CreateHost()
    {
        var host = Program.CreateHostBuilder([])
            .ConfigureServices(services => services.AddSingleton<DisposalProbe>())
            .Build();

        // Resolve the probe so the container owns an instance that must be disposed with it
        host.Services.GetRequiredService<DisposalProbe>();

        return new TrackingHost(host);
    }

    private sealed class TrackingHost(IHost host) : IHost, IAsyncDisposable
    {
        public IServiceProvider Services => host.Services;

        public Task StartAsync(CancellationToken cancellationToken = default) => host.StartAsync(cancellationToken);

        public Task StopAsync(CancellationToken cancellationToken = default) => host.StopAsync(cancellationToken);

        public void Dispose() => host.Dispose();

        public async ValueTask DisposeAsync()
        {
            DisposalProbe.RecordHostDisposal();
            if (host is IAsyncDisposable asyncDisposable)
            {
                await asyncDisposable.DisposeAsync();
            }
            else
            {
                host.Dispose();
            }
        }
    }
}
