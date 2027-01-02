using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using ControleFinanceiro.WebApi.Endpoints.Categorias.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;
using System.Net.Http.Json;

namespace ControleFinanceiro.WebApi.Tests.Autenticacao;

/// <summary>
/// A recusa da requisição sem um usuário válido no header, conferida uma vez, nas categorias: ela vem da autenticação, e
/// não de cada endpoint.
/// </summary>
[Collection(ApiCollection.Nome)]
public sealed class AutenticacaoCabecalhoTests : IAsyncLifetime
{
    private static readonly Uri _rotaCategorias = new("/api/categorias", UriKind.Relative);
    private static readonly Uri _rotaLoteCategorias = new("/api/categorias/lote", UriKind.Relative);

    private readonly ApiComPostgresFixture _api;

    public AutenticacaoCabecalhoTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Requisicao_Quando_SemCabecalho_Deve_RetornarNaoAutorizadoSemCorpo()
    {
        using HttpResponseMessage resposta = await _api.Client.GetAsync(_rotaCategorias);

        await ConferirRecusaAsync(resposta);
    }

    [Theory]
    [InlineData("nao-e-guid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task Requisicao_Quando_CabecalhoMalformado_Deve_RetornarNaoAutorizadoSemCorpo(string valor)
    {
        using HttpRequestMessage requisicao = new(HttpMethod.Get, _rotaCategorias);
        requisicao.Headers.Add("Id-Usuario", valor);

        using HttpResponseMessage resposta = await _api.Client.SendAsync(requisicao);

        await ConferirRecusaAsync(resposta);
    }

    [Theory, ApiAutoData]
    public async Task Requisicao_Quando_UsuarioNaoExiste_Deve_RetornarNaoAutorizadoSemCorpo(
        CadastrarUsuarioRequest cadastro,
        Guid idUsuarioInexistente)
    {
        await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await _api.CriarCliente(idUsuarioInexistente).GetAsync(_rotaCategorias);

        await ConferirRecusaAsync(resposta);
    }

    [Fact]
    public async Task Requisicao_Quando_InvalidaESemCabecalho_Deve_RetornarNaoAutorizadoSemCorpo()
    {
        using HttpResponseMessage resposta = await _api.Client.PostAsJsonAsync(_rotaLoteCategorias, new CadastrarLoteCategoriasRequest());

        await ConferirRecusaAsync(resposta);
    }

    private static async Task ConferirRecusaAsync(HttpResponseMessage resposta)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await resposta.Content.ReadAsStringAsync()).Should().BeEmpty();
    }
}
