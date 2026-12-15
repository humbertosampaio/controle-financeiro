using ControleFinanceiro.Infrastructure.Persistence.Outbox;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.DependencyInjection;

namespace ControleFinanceiro.WebApi.Tests.Eventos;

/// <summary>O processamento do outbox pelo container do worker, compartilhado pelos testes dos tratadores.</summary>
internal static class ProcessamentoOutboxExtensions
{
    public const int FalhasMaximas = 10;

    extension(ApiComPostgresFixture api)
    {
        /// <summary>Processa até não haver pendente, cada uma num escopo, como o worker.</summary>
        public async Task ProcessarPendentesAsync()
        {
            Result<bool> processamento;
            do
            {
                await using AsyncServiceScope escopo = api.ServicosWorker.CreateAsyncScope();
                processamento = await escopo.ServiceProvider
                    .GetRequiredService<ProcessadorOutbox>()
                    .ProcessarProximaAsync(FalhasMaximas, CancellationToken.None);
            }
            while (processamento.IsSuccess && processamento.Value);
        }
    }
}
