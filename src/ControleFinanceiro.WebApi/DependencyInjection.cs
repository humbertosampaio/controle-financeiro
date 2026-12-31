using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Application.Validation.Options;
using ControleFinanceiro.WebApi.Autenticacao;
using ControleFinanceiro.WebApi.Endpoints.Despesas;
using FastEndpoints;
using FastEndpoints.Swagger;
using FluentValidation;
using NSwag;

namespace ControleFinanceiro.WebApi;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        /// <summary>Registra os endpoints, a documentação, as opções, a autenticação e o usuário atual.</summary>
        public IServiceCollection AddWebApi()
        {
            return services
                .AddFastEndpoints()
                .SwaggerDocument(DocumentarAutenticacao)
                .AddValidatedOptions<DespesasRecorrentesOptions>(DespesasRecorrentesOptions.Secao)
                .AddValidatorsFromAssembly(typeof(WebApiAssemblyMarker).Assembly, ServiceLifetime.Transient)
                .AddSingleton(TimeProvider.System)
                .AddAutenticacaoCabecalho()
                .AddHttpContextAccessor()
                .AddTransient<IUsuarioAtual, UsuarioAtualAutenticado>();
        }
    }

    /// <summary>Troca o esquema JWT, que o FastEndpoints documenta por padrão, pelo do header do usuário.</summary>
    private static void DocumentarAutenticacao(DocumentOptions opcoes)
    {
        opcoes.EnableJWTBearerAuth = false;
        opcoes.DocumentSettings = documento => documento.AddAuth(
            AutenticacaoCabecalhoHandler.Esquema,
            new OpenApiSecurityScheme
            {
                Type = OpenApiSecuritySchemeType.ApiKey,
                In = OpenApiSecurityApiKeyLocation.Header,
                Name = AutenticacaoCabecalhoHandler.Cabecalho,
                Description = "O id do usuário. É provisório e não prova a identidade.",
            });
    }
}
