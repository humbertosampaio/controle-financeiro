using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.AdicionarCartao;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.AlterarCicloFaturaCartao;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.ListarPendenciasCartao;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using ControleFinanceiro.WebApi.Tests.Importacoes;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using ControleFinanceiro.WebApi.Tests.Usuarios.AlterarCicloFaturaCartao;
using System.Net;

namespace ControleFinanceiro.WebApi.Tests.Usuarios.ListarPendenciasCartao;

[Collection(ApiCollection.Nome)]
public sealed class ListarPendenciasCartaoEndpointTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public ListarPendenciasCartaoEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Get_Quando_FinaisCriadosPelaImportacao_Deve_ListarOsFinaisComOCicloEAOrigem(
        CadastrarUsuarioRequest cadastro,
        AdicionarCartaoRequest cartao,
        FaturaDeTeste fatura,
        ReferenciaOpenFinance referencia)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idCartaoUsuario = await _api.AdicionarCartaoAsync(idUsuario, cartao);
        Fatura completa = await ImportarCriandoCartoesAsync(idUsuario, fatura, referencia);

        ListarPendenciasCartaoResponse corpo = await ListarComSucessoAsync(idUsuario);

        corpo.Pendencias.Select(p => p.Sufixo).Should().BeEquivalentTo(completa.Sufixos.Select(s => s.ToString()));
        corpo.Pendencias.Should().OnlyContain(p =>
            p.Banco == completa.Banco
            && p.DiaVencimento == fatura.Vencimento.Value.Day
            && p.DiaFechamento == fatura.Fechamento.Day
            && p.OrigemCicloFatura == OrigemCicloFatura.OpenFinance);
        corpo.Pendencias.Should().NotContain(p => p.Id == idCartaoUsuario);
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_CicloCorrigido_Deve_TirarOsFinaisDaMesmaFaturaDaFila(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        ReferenciaOpenFinance referencia,
        AlterarCicloFaturaCartaoRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ImportarCriandoCartoesAsync(idUsuario, fatura, referencia);
        Guid idCartao = (await ListarComSucessoAsync(idUsuario)).Pendencias[0].Id;
        await _api.AlterarCicloFaturaCartaoComSucessoAsync(idUsuario, idCartao, requisicao);

        ListarPendenciasCartaoResponse corpo = await ListarComSucessoAsync(idUsuario);

        corpo.Pendencias.Should().BeEmpty();
    }

    [Fact]
    public async Task Get_Quando_IdUsuarioVazio_Deve_RetornarErroNoIdUsuario()
    {
        using HttpResponseMessage resposta = await ListarAsync(Guid.Empty);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().Equal("idUsuario");
    }

    /// <summary>
    /// A fatura completa importada sem cartões cadastrados: a importação cria um cartão por final, com o ciclo estimado da
    /// fatura e a origem Open Finance. O primeiro final é o principal da fonte, que recebe o pagamento da fatura anterior.
    /// </summary>
    private async Task<Fatura> ImportarCriandoCartoesAsync(Guid idUsuario, FaturaDeTeste fatura, ReferenciaOpenFinance referencia)
    {
        Fatura completa = fatura.Completa();
        await _api.ResolverBeneficiariosFaturaAsync(idUsuario, completa);
        await _api.ResolverCategoriasFaturaAsync(idUsuario, completa);
        CartaoOpenFinance cartaoOpenFinance = CartaoOpenFinance.Criar(completa.Banco, referencia, completa.Sufixos[0], completa.Sufixos.Skip(1));

        (await _api.ImportarFaturaAsync(idUsuario, cartaoOpenFinance, faturasCartao: [], completa)).Should().Succeed();

        return completa;
    }

    private async Task<ListarPendenciasCartaoResponse> ListarComSucessoAsync(Guid idUsuario)
    {
        using HttpResponseMessage resposta = await ListarAsync(idUsuario);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        return (await resposta.Content.ReadFromJsonAsync<ListarPendenciasCartaoResponse>())!;
    }

    private Task<HttpResponseMessage> ListarAsync(Guid idUsuario) =>
        _api.Client.GetAsync(new Uri($"/api/usuarios/{idUsuario}/cartoes/pendencias", UriKind.Relative));
}
