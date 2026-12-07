using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Application.Conciliacao;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FeatureManagement;

namespace ControleFinanceiro.Application;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Registra por varredura, como transientes, os serviços da Application (<c>*AppService</c> e
        /// <c>*ParaModeloService</c>) e cada <see cref="IEventHandler{TEvent}"/>, para que serviço ou tratador novo não
        /// peça registro à mão em cada host. As feature flags vêm da seção <c>FeatureManagement</c> da configuração, e a
        /// <see cref="IVisaoConciliacao"/> sai da <see cref="ModoAvaliacao"/>: a reaberta com ela ligada, senão a do estado
        /// gravado.
        /// </summary>
        public IServiceCollection AddApplication()
        {
            services.AddFeatureManagement();
            services
                .AddTransient<VisaoConciliacaoAtual>()
                .AddTransient<VisaoConciliacaoReaberta>()
                .AddTransient(VisaoConciliacao);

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

    private static IVisaoConciliacao VisaoConciliacao(IServiceProvider provider)
    {
        Type implementacao = ModoAvaliacao.EstaLigado(provider) ? typeof(VisaoConciliacaoReaberta) : typeof(VisaoConciliacaoAtual);
        return (IVisaoConciliacao)provider.GetRequiredService(implementacao);
    }

    private static bool EhServico(Type tipo)
    {
        return tipo.Name.EndsWith("AppService", StringComparison.Ordinal)
            || tipo.Name.EndsWith("ParaModeloService", StringComparison.Ordinal);
    }
}
