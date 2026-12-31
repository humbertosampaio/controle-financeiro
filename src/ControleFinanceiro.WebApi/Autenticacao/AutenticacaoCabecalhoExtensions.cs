using Microsoft.AspNetCore.Authentication;

namespace ControleFinanceiro.WebApi.Autenticacao;

public static class AutenticacaoCabecalhoExtensions
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Registra a autenticação pelo header, como o esquema padrão, e a autorização que os endpoints exigem.
        /// </summary>
        public IServiceCollection AddAutenticacaoCabecalho()
        {
            services
                .AddAuthentication(AutenticacaoCabecalhoHandler.Esquema)
                .AddScheme<AuthenticationSchemeOptions, AutenticacaoCabecalhoHandler>(AutenticacaoCabecalhoHandler.Esquema, configureOptions: null);

            return services.AddAuthorization();
        }
    }
}
