using Financial.CashFlow.Application.Interfaces;
using Financial.Investment.Application.Interfaces;
using Financial.Shared.Abstractions.Currencies.FxRates;

namespace Financial.Api.Hosting;

public sealed class DataFileLoadingHostedService : IHostedService
{
    // Loads here, not in StartAsync: the host builds every hosted service before it starts any, and
    // the ones registered after this one take these repositories, which would load one by one.
    public DataFileLoadingHostedService(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);

        Task.WhenAll(
                Task.Run(services.GetRequiredService<ICashFlowRepository>),
                Task.Run(services.GetRequiredService<IInvestmentRepository>),
                Task.Run(services.GetRequiredService<IFxRateStore>))
            .GetAwaiter()
            .GetResult();
    }

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
