using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.Tests.Shared.Api.Despesas;
using ControleFinanceiro.Tests.Shared.Api.Despesas.VincularTransacao;
using ControleFinanceiro.Tests.Shared.Api.Eventos;
using ControleFinanceiro.Tests.Shared.Api.Importacoes;
using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using ControleFinanceiro.WebApi.Endpoints.Despesas.CadastrarRecorrente;
using ControleFinanceiro.WebApi.Endpoints.Despesas.ListarComprasCandidatas;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;

namespace ControleFinanceiro.WebApi.Tests.Despesas.ListarComprasCandidatas;

[Collection(ApiCollection.Nome)]
public sealed class ListarComprasCandidatasEndpointTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public ListarComprasCandidatasEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Get_Quando_DuasComprasNoMesDentroDaMargem_Deve_TrazerOMesComAsDuas(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaAdiada[] compras = (await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaAdiada>()))
            .Where(despesa => despesa.Descricao == fatura.CompraRepetida.Descricao)
            .ToArray();
        compras.Should().HaveCount(2);
        Guid idRecorrente = await _api.CadastrarRecorrenteDaCompraAsync(idUsuario, compras[0], recorrente, compras[0].ValorVigente);

        ListarComprasCandidatasResponse corpo = await LerAsync(idUsuario, idRecorrente);

        corpo.Should().BeEquivalentTo(MontarEsperado(estaDentroMargem: true, compras));
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_CompraForaDaMargem_Deve_TrazerAteSerConfirmada(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaAdiada compra = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        decimal valorForaMargem = compra.ValorVigente * 2;
        Guid idRecorrente = await _api.CadastrarRecorrenteDaCompraAsync(idUsuario, compra, recorrente, valorForaMargem);
        await _api.ProcessarOutboxAsync();

        ListarComprasCandidatasResponse candidatasAntes = await LerAsync(idUsuario, idRecorrente);
        using HttpResponseMessage confirmacao = await _api.ConfirmarLigacaoRecorrenteAsync(idUsuario, compra.Id.Value, idRecorrente);
        ListarComprasCandidatasResponse candidatasDepois = await LerAsync(idUsuario, idRecorrente);

        candidatasAntes.Should().BeEquivalentTo(MontarEsperado(estaDentroMargem: false, compra));
        confirmacao.StatusCode.Should().Be(HttpStatusCode.NoContent);
        candidatasDepois.Meses.Should().BeEmpty();
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_RecorrenteNaoExiste_Deve_RetornarNaoEncontrado(CadastrarUsuarioRequest cadastro, Guid idInexistente)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await ListarAsync(idUsuario, idInexistente);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_RecorrenteDeOutroUsuario_Deve_RetornarNaoEncontrado(
        CadastrarUsuarioRequest cadastro,
        CadastrarUsuarioRequest outroCadastro,
        FaturaDeTeste outraFatura,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idOutroUsuario = await _api.CadastrarEImportarFaturaAsync(outroCadastro, outraFatura);
        DespesaAdiada compraOutroUsuario = await _api.ObterAdiadaDaCompraAsync(idOutroUsuario, outraFatura.CompraAVista);
        Guid idRecorrenteOutroUsuario = await _api.CadastrarRecorrenteDaCompraAsync(
            idOutroUsuario,
            compraOutroUsuario,
            recorrente,
            compraOutroUsuario.ValorVigente);

        using HttpResponseMessage resposta = await ListarAsync(idUsuario, idRecorrenteOutroUsuario);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_RequisicaoInvalida_Deve_RetornarErroEmCadaCampo(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await ListarAsync(idUsuario, Guid.Empty);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().Equal("idDespesaRecorrente");
    }

    private static ListarComprasCandidatasResponse MontarEsperado(bool estaDentroMargem, params DespesaAdiada[] comprasMes)
    {
        ListarComprasCandidatasResponse.Compra[] comprasEsperadas = comprasMes
            .Select(compra => new ListarComprasCandidatasResponse.Compra(
                compra.Id.Value,
                compra.Descricao,
                compra.DataOcorrencia,
                compra.ValorVigente,
                estaDentroMargem))
            .ToArray();
        MesReferencia mes = comprasMes[0].MesReferencia;

        return new([new(mes.Ano, mes.Mes, comprasEsperadas)]);
    }

    private Task<HttpResponseMessage> ListarAsync(Guid idUsuario, Guid idRecorrente)
    {
        return _api.CriarCliente(idUsuario).GetAsync(
            new Uri($"/api/despesas-recorrentes/{idRecorrente}/compras-candidatas", UriKind.Relative));
    }

    private async Task<ListarComprasCandidatasResponse> LerAsync(Guid idUsuario, Guid idRecorrente)
    {
        using HttpResponseMessage resposta = await ListarAsync(idUsuario, idRecorrente);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);

        return (await resposta.Content.ReadFromJsonAsync<ListarComprasCandidatasResponse>())!;
    }
}
