using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.Tests.Shared.Api.Beneficiarios;
using ControleFinanceiro.Tests.Shared.Api.Despesas;
using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.Listar;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;
using System.Net.Http.Json;

namespace ControleFinanceiro.WebApi.Tests.Beneficiarios.Listar;

[Collection(ApiCollection.Nome)]
public sealed class ListarBeneficiariosEndpointTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public ListarBeneficiariosEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Get_Quando_UsuarioComBeneficiarios_Deve_ListarTodosEmOrdemAlfabeticaComOsAliases(
        CadastrarUsuarioRequest cadastro,
        CadastrarLoteBeneficiariosRequest beneficiarios)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        IReadOnlyList<Guid> ids = await _api.CadastrarBeneficiariosAsync(idUsuario, beneficiarios);

        using HttpResponseMessage resposta = await ListarAsync(idUsuario);

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        ListarBeneficiariosResponse? corpo = await resposta.Content.ReadFromJsonAsync<ListarBeneficiariosResponse>();
        corpo!.Beneficiarios.Select(b => b.Nome).Should().BeInAscendingOrder(StringComparer.CurrentCultureIgnoreCase);
        corpo.Beneficiarios.Should().BeEquivalentTo(
            beneficiarios.Itens.Select((item, i) =>
                new ListarBeneficiariosResponse.Beneficiario(ids[i], item.Nome!, IdCategoria: null, [item.Alias!])));
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_DoisBeneficiariosComAMesmaCategoria_Deve_MostrarACategoriaNosDois(
        CadastrarUsuarioRequest cadastro,
        CadastrarLoteBeneficiariosRequest beneficiarios)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        IReadOnlyList<Guid> ids = await _api.CadastrarBeneficiariosAsync(idUsuario, beneficiarios);
        Guid[] idsComCategoria = [ids[0], ids[1]];
        Guid idCategoria = await _api.ObterIdCategoriaOutrosAsync(idUsuario);
        foreach (Guid idBeneficiario in idsComCategoria)
            await _api.AlterarCategoriaBeneficiarioAsync(idUsuario, idBeneficiario, idCategoria);

        using HttpResponseMessage resposta = await ListarAsync(idUsuario);

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        ListarBeneficiariosResponse? corpo = await resposta.Content.ReadFromJsonAsync<ListarBeneficiariosResponse>();
        corpo!.Beneficiarios.Where(b => b.IdCategoria == idCategoria).Select(b => b.Id).Should().BeEquivalentTo(idsComCategoria);
        corpo.Beneficiarios.Where(b => !idsComCategoria.Contains(b.Id)).Should().OnlyContain(b => b.IdCategoria == null);
    }

    private Task<HttpResponseMessage> ListarAsync(Guid idUsuario) =>
        _api.CriarCliente(idUsuario).GetAsync(new Uri("/api/beneficiarios", UriKind.Relative));
}
