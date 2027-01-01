using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Despesas.CadastrarRecorrente;
using ControleFinanceiro.WebApi.Endpoints.Despesas.PagarFatura;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using ControleFinanceiro.WebApi.Tests.Despesas.PagarFatura;
using ControleFinanceiro.WebApi.Tests.Despesas.VincularTransacao;
using ControleFinanceiro.WebApi.Tests.Importacoes;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using ControleFinanceiro.WebApi.Tests.Transferencias;

namespace ControleFinanceiro.WebApi.Tests.Eventos;

/// <summary>
/// A transferência entre duas contas do usuário, com o nome dele na saída, gravada quando o worker trata a mensagem da
/// importação de cada extrato.
/// </summary>
[Collection(ApiCollection.Nome)]
public sealed class IdentificacaoTransferenciasPropriasTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public IdentificacaoTransferenciasPropriasTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task ProcessarOutbox_Quando_EntradaChegaDepoisDaSaida_Deve_GravarATransferencia(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste origem,
        ExtratoDeTeste destino)
    {
        LancamentoConta saida = origem.MontarSaidaTransferencia(cadastro, destino);
        Extrato extratoOrigem = origem.ComSaida(saida);
        Extrato extratoDestino = destino.ComEntrada(origem.MontarEntradaTransferencia(saida, diasDepois: 0));
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResponderConexaoAsync(extratoOrigem);
        await _api.SincronizarEProcessarAsync(idUsuario);
        (await _api.ObterTransferenciasAsync()).Should().BeEmpty();

        await _api.ResponderDuasConexoesAsync(extratoOrigem, extratoDestino);
        await _api.SincronizarEProcessarAsync(idUsuario);

        await ConferirTransferenciaUnicaAsync(saida);
    }

    [Theory, ApiAutoData]
    public async Task ProcessarOutbox_Quando_SaidaChegaDepoisDaEntrada_Deve_GravarATransferencia(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste origem,
        ExtratoDeTeste destino)
    {
        LancamentoConta saida = origem.MontarSaidaTransferencia(cadastro, destino);
        Extrato extratoOrigem = origem.ComSaida(saida);
        Extrato extratoDestino = destino.ComEntrada(origem.MontarEntradaTransferencia(saida, diasDepois: 0));
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResponderConexaoAsync(extratoDestino);
        await _api.SincronizarEProcessarAsync(idUsuario);
        (await _api.ObterTransferenciasAsync()).Should().BeEmpty();

        await _api.ResponderDuasConexoesAsync(extratoDestino, extratoOrigem);
        await _api.SincronizarEProcessarAsync(idUsuario);

        await ConferirTransferenciaUnicaAsync(saida);
    }

    [Theory, ApiAutoData]
    public async Task ProcessarOutbox_Quando_ExtratosReimportados_Deve_ManterUmaTransferenciaSo(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste origem,
        ExtratoDeTeste destino)
    {
        LancamentoConta saida = origem.MontarSaidaTransferencia(cadastro, destino);
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResponderDuasConexoesAsync(
            origem.ComSaida(saida),
            destino.ComEntrada(origem.MontarEntradaTransferencia(saida, diasDepois: 0)));
        await _api.SincronizarEProcessarAsync(idUsuario);

        await _api.SincronizarEProcessarAsync(idUsuario);

        await ConferirTransferenciaUnicaAsync(saida);
    }

    [Theory, ApiAutoData]
    public async Task ProcessarOutbox_Quando_SaidaJaPagouUmaDespesa_Deve_NaoGravarTransferencia(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste origem,
        ExtratoDeTeste destino,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarDespesaRecorrenteRequest recorrente,
        MesReferencia mes)
    {
        LancamentoConta saida = origem.MontarSaidaTransferencia(cadastro, destino);
        Extrato extratoOrigem = origem.ComSaida(saida);
        Extrato extratoDestino = destino.ComEntrada(origem.MontarEntradaTransferencia(saida, diasDepois: 0));
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResponderConexaoAsync(extratoOrigem);
        await _api.SincronizarEProcessarAsync(idUsuario);
        DespesaSimples despesa = await _api.PreverSimplesAsync(idUsuario, beneficiarios, recorrente, mes);
        Transacao transacaoSaida = await _api.ObterTransacaoAsync(idUsuario, saida);
        await _api.VincularComSucessoAsync(idUsuario, despesa, transacaoSaida.Id);

        await _api.ResponderDuasConexoesAsync(extratoOrigem, extratoDestino);
        await _api.SincronizarEProcessarAsync(idUsuario);

        (await ObterTransacoesContaAsync(saida)).Should().HaveCount(2);
        (await _api.ObterTransferenciasAsync()).Should().BeEmpty();
    }

    [Theory, ApiAutoData]
    public async Task ProcessarOutbox_Quando_SaidaJaPagouUmaFatura_Deve_NaoGravarTransferencia(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste origem,
        ExtratoDeTeste destino,
        FaturaDeTeste fatura,
        PagarFaturaRequest requisicao)
    {
        LancamentoConta saida = origem.MontarSaidaTransferencia(cadastro, destino);
        Extrato extratoOrigem = origem.ComSaida(saida);
        Extrato extratoDestino = destino.ComEntrada(origem.MontarEntradaTransferencia(saida, diasDepois: 0));
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResponderConexaoAsync(extratoOrigem);
        await _api.SincronizarEProcessarAsync(idUsuario);
        await _api.ResolverEImportarFaturaAsync(idUsuario, fatura);
        DespesaAdiada despesa = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        Transacao transacaoSaida = await _api.ObterTransacaoAsync(idUsuario, saida);
        await _api.PagarFaturaComSucessoAsync(idUsuario, requisicao.Pagando(transacaoSaida, despesa.IdCartao, despesa.MesReferencia));

        await _api.ResponderDuasConexoesAsync(extratoOrigem, extratoDestino);
        await _api.SincronizarEProcessarAsync(idUsuario);

        (await ObterTransacoesContaAsync(saida)).Should().HaveCount(2);
        (await _api.ObterTransferenciasAsync()).Should().BeEmpty();
    }

    /// <summary>As duas pontas da transferência, que têm a mesma descrição.</summary>
    private async Task<List<TransacaoConta>> ObterTransacoesContaAsync(LancamentoConta saida)
    {
        return (await _api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoConta>()))
            .FindAll(t => t.Descricao == saida.Descricao);
    }

    private async Task ConferirTransferenciaUnicaAsync(LancamentoConta saida)
    {
        List<TransacaoConta> pontas = await ObterTransacoesContaAsync(saida);

        (await _api.ObterTransferenciasAsync()).Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            IdSaida = pontas.Single(t => t.EhSaida).Id,
            IdEntrada = pontas.Single(t => !t.EhSaida).Id,
            EhVigente = true,
        });
    }
}
