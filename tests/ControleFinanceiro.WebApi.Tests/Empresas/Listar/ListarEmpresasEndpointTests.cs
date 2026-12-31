using ControleFinanceiro.WebApi.Endpoints.Empresas.Cadastrar;
using ControleFinanceiro.WebApi.Endpoints.Empresas.Listar;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;
using System.Net.Http.Json;

namespace ControleFinanceiro.WebApi.Tests.Empresas.Listar;

[Collection(ApiCollection.Nome)]
public sealed class ListarEmpresasEndpointTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public ListarEmpresasEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Get_Quando_UsuarioComEmpresas_Deve_ListarTodasEmOrdemAlfabeticaComOCnpjInteiro(
        CadastrarUsuarioRequest cadastro,
        CadastrarEmpresaRequest primeiraEmpresa,
        CadastrarEmpresaRequest segundaEmpresa,
        CadastrarEmpresaRequest terceiraEmpresa)
    {
        CadastrarEmpresaRequest[] empresas =
        [
            primeiraEmpresa with { RazaoSocial = "Fictícia C" },
            segundaEmpresa with { RazaoSocial = "fictícia a" },
            terceiraEmpresa with { RazaoSocial = "Fictícia B" },
        ];
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        List<ListarEmpresasResponse.Empresa> esperadas = [];
        foreach (CadastrarEmpresaRequest empresa in empresas)
        {
            Guid idEmpresa = await _api.CadastrarEmpresaAsync(idUsuario, empresa);
            esperadas.Add(new(idEmpresa, empresa.Cnpj, empresa.RazaoSocial, empresa.Aliases));
        }

        using HttpResponseMessage resposta = await ListarAsync(idUsuario);

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        ListarEmpresasResponse? corpo = await resposta.Content.ReadFromJsonAsync<ListarEmpresasResponse>();
        corpo!.Empresas.Select(e => e.RazaoSocial).Should().Equal("fictícia a", "Fictícia B", "Fictícia C");
        corpo.Empresas.Should().BeEquivalentTo(esperadas);
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_ApenasOutroUsuarioTemEmpresa_Deve_RetornarListaVazia(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest outroCadastro,
        CadastrarEmpresaRequest empresaOutroUsuario)
    {
        Guid idOutroUsuario = await _api.CadastrarUsuarioAsync(outroCadastro);
        await _api.CadastrarEmpresaAsync(idOutroUsuario, empresaOutroUsuario);
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await ListarAsync(idUsuario);

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        ListarEmpresasResponse? corpo = await resposta.Content.ReadFromJsonAsync<ListarEmpresasResponse>();
        corpo!.Empresas.Should().BeEmpty();
    }

    [Fact]
    public async Task Get_Quando_IdUsuarioVazio_Deve_RetornarErroNoIdUsuario()
    {
        using HttpResponseMessage resposta = await ListarAsync(Guid.Empty);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().Equal("idUsuario");
    }

    private Task<HttpResponseMessage> ListarAsync(Guid idUsuario) =>
        _api.CriarCliente(idUsuario).GetAsync(new Uri($"/api/usuarios/{idUsuario}/empresas", UriKind.Relative));
}
