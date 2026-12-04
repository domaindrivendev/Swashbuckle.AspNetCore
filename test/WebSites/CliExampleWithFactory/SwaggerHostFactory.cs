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

        return host;
    }
}
