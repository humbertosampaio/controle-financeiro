using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Application.Validation.Options;
using ControleFinanceiro.Infrastructure.Persistence;
using ControleFinanceiro.Infrastructure.Persistence.Outbox;
using ControleFinanceiro.Worker.Autenticacao;
using ControleFinanceiro.Worker.Eventos;
using ControleFinanceiro.Worker.OpenFinance;
using FluentValidation;
using OpenTelemetry.Trace;

namespace ControleFinanceiro.Worker;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Registra o processamento do outbox e a sincronização diária com o Open Finance: o usuário do escopo, o despacho aos tratadores, o processador e o laço que
        /// o chama, e o laço da sincronização. O <see cref="TimeProvider"/> vem do <c>AddInfrastructurePersistence</c>. Os validadores das opções entram
        /// por varredura, como transientes: o <c>IValidateOptions</c> que os usa é singleton. O OpenTelemetry do host
        /// ouve a fonte do outbox, que abre um span por mensagem tratada; sem ela, o worker não gera trace nenhum. A
        /// <c>IFonteOpenFinance</c> vem do <c>AddInfrastructurePluggy</c>, como na API.
        /// </summary>
        public IServiceCollection AddWorker()
        {
            return services
                .AddValidatedOptions<ProcessamentoOutboxOptions>(ProcessamentoOutboxOptions.Secao)
                .AddValidatedOptions<SincronizacaoDiariaOptions>(SincronizacaoDiariaOptions.Secao)
                .AddValidatorsFromAssembly(typeof(WorkerAssemblyMarker).Assembly, ServiceLifetime.Transient)
                .AddScoped<UsuarioAtualEscopo>()
                .AddScoped<IUsuarioAtual>(provider => provider.GetRequiredService<UsuarioAtualEscopo>())
                .AddTransient<IEventDispatcher, EventDispatcher>()
                .AddProcessadorOutbox()
                .AddHostedService<ProcessamentoOutboxWorker>()
                .AddHostedService<SincronizacaoDiariaWorker>()
                .ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddSource(OutboxTelemetria.NomeFonte));
        }
    }
}
