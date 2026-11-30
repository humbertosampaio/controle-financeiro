using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Application.Validation.Options;
using ControleFinanceiro.Infrastructure.Persistence;
using ControleFinanceiro.Worker.Autenticacao;
using ControleFinanceiro.Worker.Eventos;
using FluentValidation;

namespace ControleFinanceiro.Worker;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Registra o processamento do outbox: o usuário do evento, o despacho aos tratadores, o processador e o laço que
        /// o chama. O <see cref="TimeProvider"/> vem do <c>AddInfrastructurePersistence</c>. Os validadores das opções entram
        /// por varredura, como transientes: o <c>IValidateOptions</c> que os usa é singleton.
        /// </summary>
        public IServiceCollection AddWorker()
        {
            return services
                .AddValidatedOptions<ProcessamentoOutboxOptions>(ProcessamentoOutboxOptions.Secao)
                .AddValidatorsFromAssembly(typeof(WorkerAssemblyMarker).Assembly, ServiceLifetime.Transient)
                .AddScoped<UsuarioAtualEvento>()
                .AddScoped<IUsuarioAtual>(provider => provider.GetRequiredService<UsuarioAtualEvento>())
                .AddTransient<IEventDispatcher, EventDispatcher>()
                .AddProcessadorOutbox()
                .AddHostedService<ProcessamentoOutboxWorker>();
        }
    }
}
