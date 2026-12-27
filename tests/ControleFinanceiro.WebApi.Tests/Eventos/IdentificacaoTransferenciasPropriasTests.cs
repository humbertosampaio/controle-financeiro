using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Despesas.CadastrarRecorrente;
using ControleFinanceiro.WebApi.Endpoints.Despesas.GerarDoMes;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using ControleFinanceiro.WebApi.Tests.Despesas.VincularTransacao;
using ControleFinanceiro.WebApi.Tests.Importacoes;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;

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
        LancamentoConta saida = MontarSaidaTransferencia(cadastro, origem);
        Extrato extratoOrigem = origem.ComSaida(saida);
        Extrato extratoDestino = destino.ComEntrada(saida.MontarEntradaTransferencia(diasDepois: 0));
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResponderConexaoAsync(extratoOrigem);
        await SincronizarEProcessarAsync(idUsuario);
        (await ObterTransferenciasAsync()).Should().BeEmpty();

        await _api.ResponderDuasConexoesAsync(extratoOrigem, extratoDestino);
        await SincronizarEProcessarAsync(idUsuario);

        await ConferirTransferenciaUnicaAsync(saida);
    }

    [Theory, ApiAutoData]
    public async Task ProcessarOutbox_Quando_SaidaChegaDepoisDaEntrada_Deve_GravarATransferencia(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste origem,
        ExtratoDeTeste destino)
    {
        LancamentoConta saida = MontarSaidaTransferencia(cadastro, origem);
        Extrato extratoOrigem = origem.ComSaida(saida);
        Extrato extratoDestino = destino.ComEntrada(saida.MontarEntradaTransferencia(diasDepois: 0));
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResponderConexaoAsync(extratoDestino);
        await SincronizarEProcessarAsync(idUsuario);
        (await ObterTransferenciasAsync()).Should().BeEmpty();

        await _api.ResponderDuasConexoesAsync(extratoDestino, extratoOrigem);
        await SincronizarEProcessarAsync(idUsuario);

        await ConferirTransferenciaUnicaAsync(saida);
    }

    [Theory, ApiAutoData]
    public async Task ProcessarOutbox_Quando_ExtratosReimportados_Deve_ManterUmaTransferenciaSo(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste origem,
        ExtratoDeTeste destino)
    {
        LancamentoConta saida = MontarSaidaTransferencia(cadastro, origem);
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResponderDuasConexoesAsync(
            origem.ComSaida(saida),
            destino.ComEntrada(saida.MontarEntradaTransferencia(diasDepois: 0)));
        await SincronizarEProcessarAsync(idUsuario);

        await SincronizarEProcessarAsync(idUsuario);

        await ConferirTransferenciaUnicaAsync(saida);
    }

    [Theory, ApiAutoData]
    public async Task ProcessarOutbox_Quando_SaidaJaPagouUmaDespesa_Deve_NaoGravarTransferencia(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste origem,
        ExtratoDeTeste destino,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarDespesaRecorrenteRequest recorrente,
        GerarDespesasDoMesRequest geracao)
    {
        LancamentoConta saida = MontarSaidaTransferencia(cadastro, origem);
        Extrato extratoOrigem = origem.ComSaida(saida);
        Extrato extratoDestino = destino.ComEntrada(saida.MontarEntradaTransferencia(diasDepois: 0));
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResponderConexaoAsync(extratoOrigem);
        await SincronizarEProcessarAsync(idUsuario);
        DespesaSimples despesa = await _api.GerarSimplesAsync(idUsuario, beneficiarios, recorrente, geracao);
        Transacao transacaoSaida = await _api.ObterTransacaoAsync(idUsuario, saida);
        await _api.VincularComSucessoAsync(idUsuario, despesa.Id.Value, transacaoSaida.Id.Value);

        await _api.ResponderDuasConexoesAsync(extratoOrigem, extratoDestino);
        await SincronizarEProcessarAsync(idUsuario);

        (await ObterTransacoesContaAsync(saida)).Should().HaveCount(2);
        (await ObterTransferenciasAsync()).Should().BeEmpty();
    }

    /// <summary>A saída do extrato com o nome do usuário no texto, como o Pix para outra conta dele.</summary>
    private static LancamentoConta MontarSaidaTransferencia(CadastrarUsuarioRequest cadastro, ExtratoDeTeste origem) =>
        origem.Saida.ComTextos((TextoObrigatorio)$"PIX {cadastro.Nome}", contraparte: null);

    private Task<List<TransferenciaPropria>> ObterTransferenciasAsync() => _api.ObterTodosAsync(db => db.TransferenciasProprias);

    /// <summary>Processa sem deixar mensagem pendente, para a falha do tratador não passar por falta de transferência.</summary>
    private async Task SincronizarEProcessarAsync(Guid idUsuario)
    {
        await _api.SincronizarComSucessoAsync(idUsuario);
        await _api.ProcessarOutboxAsync();
        (await _api.ObterTodosAsync(db => db.MensagensOutbox)).Should().OnlyContain(m => m.FoiProcessada);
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

        (await ObterTransferenciasAsync()).Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            IdSaida = pontas.Single(t => t.EhSaida).Id,
            IdEntrada = pontas.Single(t => !t.EhSaida).Id,
            EhVigente = true,
        });
    }
}
