using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Application.Conciliacao;
using Microsoft.Extensions.DependencyInjection;

namespace ControleFinanceiro.Application;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Registra por varredura, como transientes, os serviços da Application (<c>*AppService</c> e
        /// <c>*ParaModeloService</c>) e cada <see cref="IEventHandler{TEvent}"/>, para que serviço ou tratador novo não
        /// peça registro à mão em cada host. A <see cref="IVisaoConciliacao"/> é a do estado gravado, menos no modo de
        /// avaliação do servidor MCP (<see cref="ModoAvaliacao"/>), o único que pede a reaberta.
        /// </summary>
        public IServiceCollection AddApplication(bool reabrirConciliacao = false)
        {
            if (reabrirConciliacao)
                services.AddTransient<IVisaoConciliacao, VisaoConciliacaoReaberta>();
            else
                services.AddTransient<IVisaoConciliacao, VisaoConciliacaoAtual>();

            return services.Scan(varredura => varredura
                .FromAssemblies(typeof(ApplicationAssemblyMarker).Assembly)
                .AddClasses(classes => classes.Where(EhServico))
                .AsSelf()
                .WithTransientLifetime()
                .AddClasses(classes => classes.AssignableTo(typeof(IEventHandler<>)))
                .AsImplementedInterfaces()
                .WithTransientLifetime());
        }
    }

    private static bool EhServico(Type tipo)
    {
        return tipo.Name.EndsWith("AppService", StringComparison.Ordinal)
            || tipo.Name.EndsWith("ParaModeloService", StringComparison.Ordinal);
    }
}
