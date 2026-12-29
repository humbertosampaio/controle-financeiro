using ControleFinanceiro.Domain.Despesas;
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
        public async Task ProcessarOutboxAsync()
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

        /// <summary>
        /// Confere que as despesas gravadas são as <paramref name="esperadas"/>, campo a campo: sem isso, as entidades se
        /// comparariam só pelo id.
        /// </summary>
        public async Task DeveManterDespesasAsync(IEnumerable<Despesa> esperadas)
        {
            (await api.ObterTodosAsync(db => db.Despesas)).Should().BeEquivalentTo(esperadas, opcoes => opcoes
                .RespectingRuntimeTypes()
                .ComparingByMembers<Despesa>()
                .ComparingByMembers<ParcelaDespesa>());
        }
    }
}
