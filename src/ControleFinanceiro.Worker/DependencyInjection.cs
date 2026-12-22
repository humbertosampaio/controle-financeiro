using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Application.OpenFinance;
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
        /// Registra o processamento do outbox: o usuário do evento, o despacho aos tratadores, o processador e o laço que
        /// o chama. O <see cref="TimeProvider"/> vem do <c>AddInfrastructurePersistence</c>. Os validadores das opções entram
        /// por varredura, como transientes: o <c>IValidateOptions</c> que os usa é singleton. O OpenTelemetry do host
        /// ouve a fonte do outbox, que abre um span por mensagem tratada; sem ela, o worker não gera trace nenhum. A
        /// <see cref="IFonteOpenFinance"/> é a <see cref="FonteOpenFinanceAusente"/>: o worker não sincroniza.
        /// </summary>
        public IServiceCollection AddWorker()
        {
            return services
                .AddValidatedOptions<ProcessamentoOutboxOptions>(ProcessamentoOutboxOptions.Secao)
                .AddValidatorsFromAssembly(typeof(WorkerAssemblyMarker).Assembly, ServiceLifetime.Transient)
                .AddScoped<UsuarioAtualEvento>()
                .AddScoped<IUsuarioAtual>(provider => provider.GetRequiredService<UsuarioAtualEvento>())
                .AddTransient<IEventDispatcher, EventDispatcher>()
                .AddTransient<IFonteOpenFinance, FonteOpenFinanceAusente>()
                .AddProcessadorOutbox()
                .AddHostedService<ProcessamentoOutboxWorker>()
                .ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddSource(OutboxTelemetria.NomeFonte));
        }
    }
}
