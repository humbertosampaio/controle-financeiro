using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.Tests.Shared.Api.Despesas;
using ControleFinanceiro.Tests.Shared.Api.Despesas.VincularTransacao;
using ControleFinanceiro.Tests.Shared.Api.Eventos;
using ControleFinanceiro.Tests.Shared.Api.Importacoes;
using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using ControleFinanceiro.WebApi.Endpoints.Despesas;
using ControleFinanceiro.WebApi.Endpoints.Despesas.AlterarRecorrente;
using ControleFinanceiro.WebApi.Endpoints.Despesas.CadastrarRecorrente;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;

namespace ControleFinanceiro.WebApi.Tests.Eventos;

/// <summary>
/// As compras da fatura já importada quando o worker trata a mensagem da recorrente cadastrada ou alterada.
/// </summary>
[Collection(ApiCollection.Nome)]
public sealed class LigacaoRecorrenteTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public LigacaoRecorrenteTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task ProcessarOutbox_Quando_RecorrenteCadastradaDepoisDaFatura_Deve_LigarACompra(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaAdiada compra = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        List<Despesa> despesasImportadas = await _api.ObterTodosAsync(db => db.Despesas);
        Guid idRecorrente = await _api.CadastrarRecorrenteDaCompraAsync(idUsuario, compra, recorrente, valor: compra.ValorVigente);

        await _api.ProcessarOutboxAsync();

        await DeveEstarLigadaAsync(idUsuario, fatura, idRecorrente);
        (await _api.ObterTodosAsync(db => db.Despesas)).Should().HaveSameCount(despesasImportadas);
    }

    [Theory, ApiAutoData]
    public async Task ProcessarOutbox_Quando_MargemPassaAAceitarACompra_Deve_LigarACompra(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaAdiada compra = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        decimal valorForaMargem = compra.ValorVigente * 2;
        Guid idRecorrente = await _api.CadastrarRecorrenteDaCompraAsync(idUsuario, compra, recorrente, valorForaMargem);
        await _api.ProcessarOutboxAsync();
        (await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista)).IdDespesaRecorrente.Should().BeNull();

        await AlterarAsync(idUsuario, idRecorrente, new AlterarDespesaRecorrenteRequest { MargemValor = 60m });
        await _api.ProcessarOutboxAsync();

        await DeveEstarLigadaAsync(idUsuario, fatura, idRecorrente);
    }

    [Theory, ApiAutoData]
    public async Task ProcessarOutbox_Quando_ValorPassaAoDaCompra_Deve_LigarACompra(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaAdiada compra = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        decimal valorForaMargem = compra.ValorVigente * 2;
        Guid idRecorrente = await _api.CadastrarRecorrenteDaCompraAsync(idUsuario, compra, recorrente, valorForaMargem);
        await _api.ProcessarOutboxAsync();
        (await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista)).IdDespesaRecorrente.Should().BeNull();

        await AlterarAsync(idUsuario, idRecorrente, new AlterarDespesaRecorrenteRequest { Valor = compra.ValorVigente });
        await _api.ProcessarOutboxAsync();

        await DeveEstarLigadaAsync(idUsuario, fatura, idRecorrente);
    }

    [Theory, ApiAutoData]
    public async Task ProcessarOutbox_Quando_InicioAntecipadoParaOMesDaCompra_Deve_LigarACompra(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idUsuario = await _api.CadastrarEImportarFaturaAsync(cadastro, fatura);
        DespesaAdiada compra = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        CadastrarDespesaRecorrenteRequest recorrenteMesSeguinte = recorrente with { Inicio = MontarInicio(compra.MesReferencia.Posterior()) };
        Guid idRecorrente = await _api.CadastrarRecorrenteDaCompraAsync(idUsuario, compra, recorrenteMesSeguinte, valor: compra.ValorVigente);
        await _api.ProcessarOutboxAsync();
        (await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista)).IdDespesaRecorrente.Should().BeNull();

        await AlterarAsync(idUsuario, idRecorrente, new AlterarDespesaRecorrenteRequest { Inicio = MontarInicio(compra.MesReferencia) });
        await _api.ProcessarOutboxAsync();

        await DeveEstarLigadaAsync(idUsuario, fatura, idRecorrente);
    }

    private static InicioRecorrenteDto MontarInicio(MesReferencia mes) => new() { Ano = mes.Ano, Mes = mes.Mes };

    private async Task AlterarAsync(Guid idUsuario, Guid idRecorrente, AlterarDespesaRecorrenteRequest requisicao)
    {
        using HttpResponseMessage resposta = await _api.AlterarRecorrenteAsync(idUsuario, idRecorrente, requisicao);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    private async Task DeveEstarLigadaAsync(Guid idUsuario, FaturaDeTeste fatura, Guid idRecorrente)
    {
        DespesaAdiada compra = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        compra.IdDespesaRecorrente.Should().Be(IdDespesaRecorrente.From(idRecorrente));
        compra.LigacaoRecorrente.Should().Be(LigacaoRecorrente.Vigente);
    }
}
