using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.Tests.Shared.Api.Cartoes.AlterarCicloFatura;
using ControleFinanceiro.Tests.Shared.Api.Importacoes;
using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using ControleFinanceiro.WebApi.Endpoints.Cartoes.Adicionar;
using ControleFinanceiro.WebApi.Endpoints.Cartoes.AlterarCicloFatura;
using ControleFinanceiro.WebApi.Endpoints.Cartoes.ListarPendencias;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;

namespace ControleFinanceiro.WebApi.Tests.Cartoes.ListarPendencias;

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
        Guid idCartaoPluggy)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idCartaoUsuario = await _api.AdicionarCartaoAsync(idUsuario, cartao);
        FaturaOpenFinance completa = await ImportarCriandoCartoesAsync(idUsuario, fatura, idCartaoPluggy);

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
        Guid idCartaoPluggy,
        AlterarCicloFaturaCartaoRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ImportarCriandoCartoesAsync(idUsuario, fatura, idCartaoPluggy);
        Guid idCartao = (await ListarComSucessoAsync(idUsuario)).Pendencias[0].Id;
        await _api.AlterarCicloFaturaCartaoComSucessoAsync(idUsuario, idCartao, requisicao);

        ListarPendenciasCartaoResponse corpo = await ListarComSucessoAsync(idUsuario);

        corpo.Pendencias.Should().BeEmpty();
    }

    /// <summary>
    /// A fatura completa importada sem cartões cadastrados: a importação cria um cartão por final, com o ciclo estimado da
    /// fatura e a origem Open Finance. O primeiro final é o principal da fonte, que recebe o pagamento da fatura anterior.
    /// </summary>
    private async Task<FaturaOpenFinance> ImportarCriandoCartoesAsync(Guid idUsuario, FaturaDeTeste fatura, Guid idCartaoPluggy)
    {
        FaturaOpenFinance completa = fatura.Completa();
        await _api.ResolverBeneficiariosFaturaAsync(idUsuario, completa);
        CartaoOpenFinance cartaoOpenFinance = SincronizacaoExtensions.CriarCartaoOpenFinance(idCartaoPluggy, completa.Banco, completa);

        (await _api.ImportarFaturaAsync(idUsuario, cartaoOpenFinance, completa)).Importacao.Should().NotBeNull();

        return completa;
    }

    private async Task<ListarPendenciasCartaoResponse> ListarComSucessoAsync(Guid idUsuario)
    {
        using HttpResponseMessage resposta = await ListarAsync(idUsuario);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        return (await resposta.Content.ReadFromJsonAsync<ListarPendenciasCartaoResponse>())!;
    }

    private Task<HttpResponseMessage> ListarAsync(Guid idUsuario) =>
        _api.CriarCliente(idUsuario).GetAsync(new Uri("/api/cartoes/pendencias", UriKind.Relative));
}
