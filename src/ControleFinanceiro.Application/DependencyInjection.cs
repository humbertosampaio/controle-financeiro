using Microsoft.Extensions.DependencyInjection;

namespace ControleFinanceiro.Application;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Registra por varredura, como transientes, os serviços da Application (<c>*AppService</c> e
        /// <c>*ParaModeloService</c>), para que serviço novo não peça registro à mão em cada host.
        /// </summary>
        public IServiceCollection AddApplication()
        {
            return services.Scan(varredura => varredura
                .FromAssemblies(typeof(ApplicationAssemblyMarker).Assembly)
                .AddClasses(classes => classes.Where(EhServico))
                .AsSelf()
                .WithTransientLifetime());
        }
    }

    private static bool EhServico(Type tipo)
    {
        return tipo.Name.EndsWith("AppService", StringComparison.Ordinal)
            || tipo.Name.EndsWith("ParaModeloService", StringComparison.Ordinal);
    }
}
