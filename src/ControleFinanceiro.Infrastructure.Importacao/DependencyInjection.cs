using ControleFinanceiro.Application.Importacoes;
using ControleFinanceiro.Infrastructure.Importacao.C6;
using ControleFinanceiro.Infrastructure.Importacao.MercadoPago;
using Microsoft.Extensions.DependencyInjection;

namespace ControleFinanceiro.Infrastructure.Importacao;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Registra um <see cref="ILeitorExtrato"/>, um <see cref="ILeitorExtratoContaInformada"/>, um
        /// <see cref="ILeitorFatura"/> ou um <see cref="ILeitorFaturaVencimentoInformado"/> por fonte; a importação escolhe
        /// pela fonte.
        /// </summary>
        public IServiceCollection AddInfrastructureImportacao()
        {
            return services
                .AddTransient<ILeitorExtrato, LeitorExtratoContaC6>()
                .AddTransient<ILeitorExtratoContaInformada, LeitorExtratoContaMercadoPago>()
                .AddTransient<ILeitorFaturaVencimentoInformado, LeitorFaturaCartaoC6>()
                .AddTransient<ILeitorFatura, LeitorFaturaCartaoMercadoPago>();
        }
    }
}
