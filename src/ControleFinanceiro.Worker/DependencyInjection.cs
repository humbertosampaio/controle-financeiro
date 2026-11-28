using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Infrastructure.Persistence;
using ControleFinanceiro.Worker.Autenticacao;
using ControleFinanceiro.Worker.Eventos;

namespace ControleFinanceiro.Worker;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Registra o processamento do outbox: o usuário do evento, o despacho aos tratadores, o processador e o laço que
        /// o chama. O <see cref="TimeProvider"/> vem do <c>AddInfrastructurePersistence</c>.
        /// </summary>
        public IServiceCollection AddWorker(IConfiguration configuration)
        {
            return services
                .Configure<OpcoesProcessamentoOutbox>(configuration.GetSection(OpcoesProcessamentoOutbox.Secao))
                .AddScoped<UsuarioAtualEvento>()
                .AddScoped<IUsuarioAtual>(provider => provider.GetRequiredService<UsuarioAtualEvento>())
                .AddTransient<IEventDispatcher, EventDispatcher>()
                .AddProcessadorOutbox()
                .AddHostedService<ProcessamentoOutboxWorker>();
        }
    }
}
