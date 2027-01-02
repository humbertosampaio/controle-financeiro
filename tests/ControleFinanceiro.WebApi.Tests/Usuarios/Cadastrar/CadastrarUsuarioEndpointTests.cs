using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Net.Http.Json;

namespace ControleFinanceiro.WebApi.Tests.Usuarios.Cadastrar;

[Collection(ApiCollection.Nome)]
public sealed class CadastrarUsuarioEndpointTests : IAsyncLifetime
{
    private static readonly Uri _rota = new("/api/usuarios", UriKind.Relative);

    private readonly ApiComPostgresFixture _api;

    public CadastrarUsuarioEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Post_Quando_RequisicaoValida_Deve_GravarOUsuarioRecebido(
        [Frozen] Usuario esperado,
        CadastrarUsuarioRequest requisicao)
    {
        using HttpResponseMessage resposta = await _api.Client.PostAsJsonAsync(_rota, requisicao);

        resposta.StatusCode.Should().Be(HttpStatusCode.Created);
        CadastrarUsuarioResponse? corpo = await resposta.Content.ReadFromJsonAsync<CadastrarUsuarioResponse>();
        Usuario gravado = await LerUnicoUsuarioAsync();
        corpo!.Id.Should().Be(gravado.Id);
        gravado.Should().BeEquivalentTo(esperado, options => options
            .ComparingByMembers<Usuario>()
            .ComparingByMembers<DescontoSalarial>()
            .Excluding(membro => membro.Name == nameof(Usuario.Id)));
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_RequisicaoValida_Deve_CriarACategoriaOutrosDoUsuario(CadastrarUsuarioRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(requisicao);

        List<CategoriaDespesa> categorias = await _api.ObterTodosAsync(db => db.Categorias);
        CategoriaDespesa outros = categorias.Should().ContainSingle().Subject;
        outros.IdUsuario.Should().Be(IdUsuario.From(idUsuario));
        outros.Nome.Should().Be(CategoriaDespesa.NomeOutros);
        outros.Aliases.Should().BeEmpty();
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_RendaEDescontoZero_Deve_GravarOZero(CadastrarUsuarioRequest requisicao)
    {
        CadastrarUsuarioRequest requisicaoValoresZero = requisicao with
        {
            RendaBruta = 0m,
            DescontosSalariais = [requisicao.DescontosSalariais.First() with { Valor = 0m }],
        };

        using HttpResponseMessage resposta = await _api.Client.PostAsJsonAsync(_rota, requisicaoValoresZero);

        resposta.StatusCode.Should().Be(HttpStatusCode.Created);
        Usuario gravado = await LerUnicoUsuarioAsync();
        gravado.RendaBruta.Should().Be(ReaisNaoNegativo.Zero);
        gravado.DescontosSalariais.Should().ContainSingle().Which.Valor.Should().Be(ReaisNaoNegativo.Zero);
    }

    [Theory, ApiAutoData]
    public async Task Post_Quando_RequisicaoInvalida_Deve_RetornarErroEmCadaCampo(CadastrarUsuarioRequest requisicao)
    {
        DescontoSalarialDto desconto = requisicao.DescontosSalariais.First() with { Descricao = "", Valor = -0.01m };
        CadastrarUsuarioRequest invalida = requisicao with
        {
            Nome = "",
            RendaBruta = -0.01m,
            DescontosSalariais = [desconto],
        };

        using HttpResponseMessage resposta = await _api.Client.PostAsJsonAsync(_rota, invalida);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().BeEquivalentTo(
            "nome",
            "rendaBruta",
            "descontosSalariais[0].descricao",
            "descontosSalariais[0].valor");
        (await _api.ConsultarAsync(db => db.Usuarios.CountAsync())).Should().Be(0);
    }

    private Task<Usuario> LerUnicoUsuarioAsync()
    {
        return _api.ConsultarAsync(db => db.Usuarios.AsNoTracking().SingleAsync());
    }
}
