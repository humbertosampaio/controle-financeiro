using ControleFinanceiro.Application.OpenFinance;
using ControleFinanceiro.Application.Validation.Options;
using ControleFinanceiro.Infrastructure.Pluggy.Options;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace ControleFinanceiro.Infrastructure.Pluggy;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Registra a <see cref="IFonteOpenFinance"/> pela Pluggy, transiente: cada instância autentica uma vez e serve a
        /// uma sincronização. A seção <see cref="PluggyOptions.Secao"/> é obrigatória e conferida na partida.
        /// </summary>
        public IServiceCollection AddInfrastructurePluggy()
        {
            services.AddHttpClient<PluggyClient>();

            return services
                .AddValidatedOptions<PluggyOptions>(PluggyOptions.Secao)
                .AddValidatorsFromAssembly(typeof(PluggyAssemblyMarker).Assembly, ServiceLifetime.Transient)
                .AddTransient<IFonteOpenFinance, FontePluggy>();
        }
    }
}
