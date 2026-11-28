using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.WebApi.Autenticacao;
using FastEndpoints;
using FastEndpoints.Swagger;

namespace ControleFinanceiro.WebApi;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        /// <summary>Registra os endpoints, a documentação e o usuário atual da rota.</summary>
        public IServiceCollection AddWebApi()
        {
            return services
                .AddFastEndpoints()
                .SwaggerDocument()
                .AddSingleton(TimeProvider.System)
                .AddHttpContextAccessor()
                .AddTransient<IUsuarioAtual, UsuarioAtualRota>();
        }
    }
}
