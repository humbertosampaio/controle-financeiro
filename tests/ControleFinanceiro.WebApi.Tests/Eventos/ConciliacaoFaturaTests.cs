using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Importacoes.Eventos;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Infrastructure.Persistence.Outbox;
using ControleFinanceiro.WebApi.Endpoints.Despesas.CadastrarRecorrente;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using ControleFinanceiro.WebApi.Tests.Despesas.GerarDoMes;
using ControleFinanceiro.WebApi.Tests.Despesas.VincularTransacao;
using ControleFinanceiro.WebApi.Tests.Importacoes;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Text.Json;

namespace ControleFinanceiro.WebApi.Tests.Eventos;

/// <summary>A fatura conciliada quando o worker trata a mensagem da importação dela: parcelas, estornos e ligação às recorrentes.</summary>
[Collection(ApiCollection.Nome)]
public sealed class ConciliacaoFaturaTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public ConciliacaoFaturaTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task ProcessarProxima_Quando_FaturaComEstornoDaParcela_Deve_CobrarEstornarECancelarAsSeguintesNaMesmaMensagem(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura)
    {
        Guid idUsuario = await ImportarComEstornoDaParcelaAsync(cadastro, fatura);
        Transacao compra = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraParcelada);
        Transacao estorno = await _api.ObterTransacaoAsync(idUsuario, FaturaDeTeste.MontarEstornoIntegral(fatura.CompraParcelada));

        await using AsyncServiceScope escopo = _api.ServicosWorker.CreateAsyncScope();
        Result<bool> processamento = await escopo.ServiceProvider
            .GetRequiredService<ProcessadorOutbox>()
            .ProcessarProximaAsync(ProcessamentoOutboxExtensions.FalhasMaximas, CancellationToken.None);

        processamento.Should().Succeed().Which.Should().BeTrue();
        DespesaParcelada gravada = (await _api.ObterParceladasAsync()).Single();
        ParcelaDespesa parcelaEstornada = gravada.Parcelas.Single(p => p.NumeroParcela == fatura.Parcela.Numero);
        parcelaEstornada.Pagamento.Status.Should().Be(StatusPagamento.Estornado);
        parcelaEstornada.Cobranca!.IdTransacao.Should().Be(compra.Id);
        parcelaEstornada.Cobranca.IdTransacaoEstorno.Should().Be(estorno.Id);
        gravada.Parcelas
            .Where(p => p.NumeroParcela > fatura.Parcela.Numero)
            .Should().OnlyContain(p => p.Pagamento.Status == StatusPagamento.Cancelado);
    }

    [Theory, ApiAutoData]
    public async Task ProcessarOutbox_Quando_FaturaSeguinteCobraAParcelaCancelada_Deve_ReabrirAParcela(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura)
    {
        Guid idUsuario = await ImportarComEstornoDaParcelaAsync(cadastro, fatura);
        await _api.ProcessarOutboxAsync();
        await _api.ImportarFaturaComSucessoAsync(idUsuario, fatura.NaFaturaSeguinte());

        await _api.ProcessarOutboxAsync();

        IReadOnlyList<ParcelaDespesa> parcelas = (await _api.ObterParceladasAsync()).Single().Parcelas;
        parcelas.Single(p => p.NumeroParcela == fatura.Parcela.Numero).Pagamento.Status.Should().Be(StatusPagamento.Estornado);
        ParcelaDespesa parcelaReaberta = parcelas.Single(p => p.NumeroParcela == fatura.ParcelaSeguinte.Numero);
        parcelaReaberta.Pagamento.Status.Should().Be(StatusPagamento.Pendente);
        parcelaReaberta.TemCobranca.Should().BeTrue();
    }

    [Theory, ApiAutoData]
    public async Task ProcessarOutbox_Quando_CompraServeARecorrente_Deve_LigarACompra(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        Guid idRecorrente = await ImportarDepoisDaRecorrenteAsync(idUsuario, fatura, fatura.Completa(), recorrente);

        DespesaAdiada compra = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        compra.IdDespesaRecorrente.Should().Be(IdDespesaRecorrente.From(idRecorrente));
        compra.LigacaoRecorrente.Should().Be(LigacaoRecorrente.Vigente);
    }

    [Theory, ApiAutoData]
    public async Task ProcessarOutbox_Quando_CompraDaRecorrenteVeioEstornada_Deve_NaoLigar(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        await ImportarDepoisDaRecorrenteAsync(idUsuario, fatura, fatura.ComEstornoIntegral(fatura.CompraAVista), recorrente);

        DespesaAdiada compra = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        compra.Pagamento.Status.Should().Be(StatusPagamento.Estornado);
        compra.IdDespesaRecorrente.Should().BeNull();
    }

    // A mensagem da recorrente sai da fila antes da mensagem da fatura e já encontra a compra e o estorno gravados.
    [Theory, ApiAutoData]
    public async Task ProcessarOutbox_Quando_RecorrenteTratadaAntesDaFaturaComEstorno_Deve_NaoLigar(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        FaturaOpenFinance faturaComEstorno = fatura.ComEstornoIntegral(fatura.CompraAVista);
        await CadastrarRecorrenteDaCompraAsync(idUsuario, fatura, faturaComEstorno, recorrente);
        await _api.ImportarFaturaComSucessoAsync(idUsuario, faturaComEstorno);

        await _api.ProcessarOutboxAsync();

        DespesaAdiada compra = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        compra.Pagamento.Status.Should().Be(StatusPagamento.Estornado);
        compra.IdDespesaRecorrente.Should().BeNull();
    }

    // A ligação percorre todos os meses importados, então a fatura seguinte passa de novo pela compra desta.
    [Theory, ApiAutoData]
    public async Task ProcessarOutbox_Quando_FaturaSeguinteChegaComALigacaoDesfeita_Deve_NaoRefazer(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ImportarDepoisDaRecorrenteAsync(idUsuario, fatura, fatura.Completa(), recorrente);
        DespesaAdiada ligada = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        using HttpResponseMessage resposta = await _api.Client.DeleteAsync(
            new Uri($"/api/usuarios/{idUsuario}/despesas/{ligada.Id.Value}/recorrente", UriKind.Relative));
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await _api.ImportarFaturaComSucessoAsync(idUsuario, fatura.NaFaturaSeguinte());

        await _api.ProcessarOutboxAsync();

        DespesaAdiada compra = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        compra.IdDespesaRecorrente.Should().BeNull();
        compra.LigacaoRecorrente.Should().Be(LigacaoRecorrente.Desfeita);
    }

    [Theory, ApiAutoData]
    public async Task ProcessarOutbox_Quando_EventosDaFaturaTratadosDeNovo_Deve_NaoMudarAsDespesas(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ImportarDepoisDaRecorrenteAsync(idUsuario, fatura, fatura.Completa(), recorrente);
        List<Despesa> conciliadas = await _api.ObterTodosAsync(db => db.Despesas);

        await TratarDeNovoAsync();

        await _api.DeveManterDespesasAsync(conciliadas);
    }

    /// <summary>
    /// Cadastra a recorrente da <see cref="FaturaDeTeste.CompraAVista"/> e trata a mensagem dela antes de importar a
    /// <paramref name="fatura"/>: quem liga a compra é a mensagem da fatura.
    /// </summary>
    /// <returns>O id da recorrente.</returns>
    private async Task<Guid> ImportarDepoisDaRecorrenteAsync(
        Guid idUsuario,
        FaturaDeTeste cenario,
        FaturaOpenFinance fatura,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        Guid idRecorrente = await CadastrarRecorrenteDaCompraAsync(idUsuario, cenario, fatura, recorrente);
        await _api.ProcessarOutboxAsync();
        await _api.ImportarFaturaComSucessoAsync(idUsuario, fatura);
        await _api.ProcessarOutboxAsync();

        return idRecorrente;
    }

    /// <summary>
    /// Resolve as pendências da fatura e cadastra a recorrente da compra à vista dela. As mensagens dos aliases já ficam
    /// tratadas, e a da recorrente, pendente.
    /// </summary>
    private async Task<Guid> CadastrarRecorrenteDaCompraAsync(
        Guid idUsuario,
        FaturaDeTeste cenario,
        FaturaOpenFinance fatura,
        CadastrarDespesaRecorrenteRequest recorrente)
    {
        await _api.ResolverPendenciasFaturaAsync(idUsuario, fatura);
        await _api.ProcessarOutboxAsync();
        Beneficiario beneficiario = (await _api.ObterTodosAsync(db => db.Beneficiarios))
            .Single(b => b.PossuiAlias(cenario.CompraAVista.AliasTextoBeneficiario!));
        Cartao cartaoFisico = (await _api.ObterTodosAsync(db => db.Cartoes)).Single(c => c.Sufixo == cenario.SufixoFisico);

        return await _api.CadastrarRecorrenteNoCreditoAsync(
            idUsuario,
            beneficiario.Id,
            cartaoFisico.Id,
            recorrente,
            valor: cenario.CompraAVista.Valor * -1);
    }

    /// <summary>Entrega de novo ao tratador cada evento de fatura gravado, como numa mensagem tratada duas vezes.</summary>
    private async Task TratarDeNovoAsync()
    {
        List<MensagemOutbox> mensagens = await _api.ObterTodosAsync(db => db.MensagensOutbox.Where(m => m.Tipo == "fatura-cartao-importada"));
        mensagens.Should().NotBeEmpty();
        foreach (MensagemOutbox mensagem in mensagens)
        {
            await using AsyncServiceScope escopo = _api.ServicosWorker.CreateAsyncScope();
            await escopo.ServiceProvider
                .GetRequiredService<IEventDispatcher>()
                .DispatchAsync(JsonSerializer.Deserialize<FaturaCartaoImportadaEvent>(mensagem.Conteudo)!, CancellationToken.None);
            await escopo.ServiceProvider.GetRequiredService<IUnitOfWork>().CommitAsync(CancellationToken.None);
        }
    }

    /// <summary>
    /// A fatura com o estorno da parcela dela, importada depois de processadas as mensagens dos aliases: as pendentes são só
    /// as da fatura.
    /// </summary>
    private async Task<Guid> ImportarComEstornoDaParcelaAsync(CadastrarUsuarioRequest cadastro, FaturaDeTeste cenario)
    {
        FaturaOpenFinance fatura = cenario.ComEstornoIntegral(cenario.CompraParcelada);
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverPendenciasFaturaAsync(idUsuario, fatura);
        await _api.ProcessarOutboxAsync();
        await _api.ImportarFaturaComSucessoAsync(idUsuario, fatura);

        return idUsuario;
    }
}
