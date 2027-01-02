using System.Net;
using WireMock.Client;
using WireMock.Client.Builders;
using WireMock.Client.Extensions;
using WireMock.Net.Testcontainers;

namespace ControleFinanceiro.Tests.Shared.Api.Infraestrutura;

/// <summary>
/// A Pluggy dos testes, simulada num container do WireMock.Net. A API dos testes a chama pelo adaptador, pelo SDK e pelo
/// <see cref="HttpClient"/> de produção: só o endereço da seção <c>Pluggy</c> aponta para ela. Cada teste registra as
/// respostas que quer pela <see cref="Administracao"/> e lê ali as requisições recebidas.
/// </summary>
public sealed class PluggySimulada : IAsyncDisposable
{
    /// <summary>A imagem que o builder do <c>WireMock.Net.Testcontainers</c> usa no Linux.</summary>
    public const string Imagem = "sheyenrath/wiremock.net-alpine";

    /// <summary>
    /// A tag da imagem. Nem toda versão do pacote ganha imagem no Docker Hub: a tag é a da última imagem publicada até a
    /// versão do pacote, da mesma major.
    /// </summary>
    public const string Tag = "2.36.0";

    public const string Completa = $"{Imagem}:{Tag}";

    /// <summary>A rota em que o SDK troca o clientId e o clientSecret pela apiKey.</summary>
    private const string RotaAutenticacao = "/auth";

    private const string ApiKey = "api-key-testes";

    /// <summary>
    /// A prioridade da autenticação padrão, abaixo da de qualquer resposta que o teste registre: a falha da autenticação
    /// que um teste registra vence a apiKey. No WireMock, o número menor vence.
    /// </summary>
    private const int PrioridadeAutenticacaoPadrao = 100;

    private readonly WireMockContainer _container = new WireMockContainerBuilder()
        .WithImage(Completa)
        .Build();

    private IWireMockAdminApi? _administracao;

    /// <summary>O endereço da Pluggy simulada, para a seção <c>Pluggy:Url</c> da API dos testes.</summary>
    public Uri Url => new(_container.GetPublicUrl());

    /// <summary>A API de administração do WireMock: as respostas registradas e as requisições recebidas.</summary>
    public IWireMockAdminApi Administracao =>
        _administracao ?? throw new InvalidOperationException("A Pluggy simulada ainda não subiu.");

    public async Task IniciarAsync()
    {
        await _container.StartAsync();
        _administracao = _container.CreateWireMockAdminClient();
        await ResetarAsync();
    }

    /// <summary>
    /// Apaga as respostas registradas e as requisições recebidas, e registra de novo o <c>POST /auth</c>, que responde a
    /// apiKey a qualquer credencial: todo teste parte só com a autenticação respondida.
    /// </summary>
    public async Task ResetarAsync()
    {
        await Administracao.DeleteMappingsAsync();
        await Administracao.DeleteRequestsAsync();

        AdminApiMappingBuilder respostas = Administracao.GetMappingBuilder();
        respostas.Given(resposta => resposta
            .WithPriority(PrioridadeAutenticacaoPadrao)
            .WithRequest(requisicao => requisicao.UsingPost().WithPath(RotaAutenticacao))
            .WithResponse(corpo => corpo
                .WithStatusCode(HttpStatusCode.OK)
                .WithBodyAsJson(new { apiKey = ApiKey })));
        await respostas.BuildAndPostAsync();
    }

    public ValueTask DisposeAsync() => _container.DisposeAsync();
}
