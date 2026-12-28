using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Application.Validation.Options;
using ControleFinanceiro.WebApi.Autenticacao;
using ControleFinanceiro.WebApi.Endpoints.Despesas;
using FastEndpoints;
using FastEndpoints.Swagger;
using FluentValidation;

namespace ControleFinanceiro.WebApi;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        /// <summary>Registra os endpoints, a documentação, as opções e o usuário atual da rota.</summary>
        public IServiceCollection AddWebApi()
        {
            return services
                .AddFastEndpoints()
                .SwaggerDocument()
                .AddValidatedOptions<DespesasRecorrentesOptions>(DespesasRecorrentesOptions.Secao)
                .AddValidatorsFromAssembly(typeof(WebApiAssemblyMarker).Assembly, ServiceLifetime.Transient)
                .AddSingleton(TimeProvider.System)
                .AddHttpContextAccessor()
                .AddTransient<IUsuarioAtual, UsuarioAtualRota>();
        }
    }
}
