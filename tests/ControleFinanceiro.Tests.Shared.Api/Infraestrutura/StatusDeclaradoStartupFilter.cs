using FastEndpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;

namespace ControleFinanceiro.Tests.Shared.Api.Infraestrutura;

/// <summary>
/// Faz falhar a requisição cuja resposta o endpoint não declara, no status ou no content type: é dessa declaração, do
/// <c>Configure</c> ou inferida pelo FastEndpoints, que sai o documento do Swagger. Com ele na API da fixture, todo teste de
/// endpoint confere também que o documento traz o status recebido. O tipo do response e o status declarado que o endpoint
/// nunca envia ficam de fora.
/// </summary>
public sealed class StatusDeclaradoStartupFilter : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
    {
        return app =>
        {
            app.Use(async (HttpContext contexto, RequestDelegate proximo) =>
            {
                contexto.Response.OnStarting(() =>
                {
                    ConferirDeclaracao(contexto);
                    return Task.CompletedTask;
                });
                await proximo(contexto);
            });
            next(app);
        };
    }

    private static void ConferirDeclaracao(HttpContext contexto)
    {
        // Sem endpoint do FastEndpoints, como na rota que não existe e no health check, não há o que declarar.
        if (contexto.GetEndpoint()?.Metadata is not EndpointMetadataCollection metadados
            || metadados.GetMetadata<EndpointDefinition>() is not EndpointDefinition definicao)
        {
            return;
        }

        int status = contexto.Response.StatusCode;
        string? tipoCorpo = contexto.Response.ContentType?.Split(';')[0];
        bool declarado = metadados
            .GetOrderedMetadata<IProducesResponseTypeMetadata>()
            .Where(resposta => resposta.StatusCode == status)
            .Any(resposta => tipoCorpo is null ? !resposta.ContentTypes.Any() : resposta.ContentTypes.Contains(tipoCorpo));

        if (!declarado)
        {
            throw new InvalidOperationException(
                $"O {definicao.EndpointType.Name} enviou {status} com o corpo '{tipoCorpo ?? "vazio"}', que o Configure dele não declara.");
        }
    }
}
