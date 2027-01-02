using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Infrastructure.Persistence.Outbox;
using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;
using System.Text.Json;

namespace ControleFinanceiro.Tests.Shared.Api.Eventos;

/// <summary>O processamento do outbox pelo container do worker, compartilhado pelos testes dos tratadores.</summary>
public static class ProcessamentoOutboxExtensions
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

        /// <summary>Entrega de novo ao tratador cada evento do tipo já gravado, como numa mensagem tratada duas vezes.</summary>
        public async Task TratarDeNovoAsync<TEvento>()
            where TEvento : IDomainEvent
        {
            TEvento[] eventos = await api.ListarEventosAsync<TEvento>();
            eventos.Should().NotBeEmpty();
            foreach (TEvento evento in eventos)
                await api.TratarAsync(evento);
        }

        /// <summary>Os eventos do tipo gravados no outbox, já processados ou não.</summary>
        public async Task<TEvento[]> ListarEventosAsync<TEvento>()
            where TEvento : IDomainEvent
        {
            string nome = typeof(TEvento).GetCustomAttribute<DomainEventNameAttribute>()!.Name;
            List<MensagemOutbox> mensagens = await api.ObterTodosAsync(db => db.MensagensOutbox.Where(m => m.Tipo == nome));

            return mensagens.Select(m => JsonSerializer.Deserialize<TEvento>(m.Conteudo)!).ToArray();
        }

        /// <summary>Entrega o evento ao tratador e grava o efeito, sem passar pela fila.</summary>
        public async Task TratarAsync(IDomainEvent evento)
        {
            await using AsyncServiceScope escopo = api.ServicosWorker.CreateAsyncScope();
            await escopo.ServiceProvider
                .GetRequiredService<IEventDispatcher>()
                .DispatchAsync(evento, CancellationToken.None);
            await escopo.ServiceProvider.GetRequiredService<IUnitOfWork>().CommitAsync(CancellationToken.None);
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
