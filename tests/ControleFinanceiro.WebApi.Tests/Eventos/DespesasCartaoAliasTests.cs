using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Beneficiarios.Eventos;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Infrastructure.Persistence;
using ControleFinanceiro.Infrastructure.Persistence.Outbox;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Despesas.CadastrarRecorrente;
using ControleFinanceiro.WebApi.Endpoints.Despesas.PagarFatura;
using ControleFinanceiro.WebApi.Endpoints.Empresas.Cadastrar;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using ControleFinanceiro.WebApi.Tests.Despesas.GerarDoMes;
using ControleFinanceiro.WebApi.Tests.Despesas.PagarFatura;
using ControleFinanceiro.WebApi.Tests.Despesas.VincularTransacao;
using ControleFinanceiro.WebApi.Tests.Empresas;
using ControleFinanceiro.WebApi.Tests.Importacoes;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using ControleFinanceiro.WebApi.Tests.Transferencias;
using CSharpFunctionalExtensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;

namespace ControleFinanceiro.WebApi.Tests.Eventos;

/// <summary>
/// A fatura importada antes dos aliases dos beneficiários, e as despesas do cartão criadas quando o worker trata as
/// mensagens dos aliases cadastrados depois.
/// </summary>
[Collection(ApiCollection.Nome)]
public sealed class DespesasCartaoAliasTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public DespesasCartaoAliasTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task ProcessarOutbox_Quando_AliasCadastradoDepoisDaImportacao_Deve_CriarAsDespesasECobrarAParcela(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ImportarFaturaSemBeneficiariosAsync(idUsuario, fatura);
        await _api.ResolverBeneficiariosFaturaAsync(idUsuario, fatura.Completa());

        await _api.ProcessarOutboxAsync();

        IReadOnlyList<DespesaAdiada> adiadas = await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaAdiada>());
        adiadas.Should()
            .HaveSameCount(fatura.ComprasAVista)
            .And.OnlyContain(d => d.Cobranca != null && !d.Pagamento.EstaPago);
        Transacao parcela = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraParcelada);
        ParcelaDespesa cobrada = (await _api.ObterParceladasAsync()).Single().Parcelas.Single(p => p.TemCobranca);
        cobrada.NumeroParcela.Should().Be(fatura.Parcela.Numero);
        cobrada.Cobranca.Should().Be(new Cobranca(parcela.Id, parcela.ValorAbsoluto));
    }

    [Theory, ApiAutoData]
    public async Task ProcessarOutbox_Quando_ComprasGemeasDeTextosDoMesmoBeneficiario_Deve_CriarECobrarUmaDespesaPorCompra(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        TextoObrigatorio outroTexto)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        LancamentoCartao gemea = await ImportarGemeasECadastrarAliasesAsync(idUsuario, fatura, outroTexto);

        await _api.ProcessarOutboxAsync();

        Transacao transacaoCompra = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraParcelada);
        Transacao transacaoGemea = await _api.ObterTransacaoAsync(idUsuario, gemea);
        Cobranca cobrancaCompra = new(transacaoCompra.Id, transacaoCompra.ValorAbsoluto);
        Cobranca cobrancaGemea = new(transacaoGemea.Id, transacaoGemea.ValorAbsoluto);
        (await _api.ObterParceladasAsync())
            .Select(d => d.Parcelas.Single(p => p.TemCobranca))
            .Select(p => (p.ValorProjetado, p.Cobranca))
            .Should().BeEquivalentTo([(fatura.CompraParcelada.ValorAbsoluto, cobrancaCompra), (gemea.ValorAbsoluto, cobrancaGemea)]);
    }

    [Theory, ApiAutoData]
    public async Task ProcessarOutbox_Quando_EventosDosAliasesTratadosDeNovo_Deve_NaoDuplicar(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        TextoObrigatorio outroTexto)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ImportarGemeasECadastrarAliasesAsync(idUsuario, fatura, outroTexto);
        await _api.ProcessarOutboxAsync();
        List<Despesa> criadas = await _api.ObterTodosAsync(db => db.Despesas);

        await TratarDeNovoAsync();

        await _api.DeveManterDespesasAsync(criadas);
    }

    // O alias novo não cria despesa, porque a compra já tem a dela, mas libera a parcela que esperava por ele.
    [Theory, ApiAutoData]
    public async Task ProcessarOutbox_Quando_AliasDoOutroTextoDaCompraCadastradoDepois_Deve_CobrarAParcelaSemCriarDespesa(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        TextoObrigatorio outroTexto)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarFaturaAsync(idUsuario, fatura);
        await _api.ProcessarOutboxAsync();
        await _api.ImportarFaturaComSucessoAsync(idUsuario, fatura.NaFaturaSeguinte(outroTexto));
        await _api.ProcessarOutboxAsync();
        DespesaParcelada despesa = (await _api.ObterParceladasAsync()).Single();
        await _api.AtribuirAliasAsync(idUsuario, despesa.IdBeneficiario, outroTexto);

        await _api.ProcessarOutboxAsync();

        (await _api.ObterParceladasAsync())
            .Should().ContainSingle()
            .Which.Parcelas
            .Where(p => p.TemCobranca)
            .Select(p => p.NumeroParcela)
            .Should().BeEquivalentTo([fatura.Parcela.Numero, fatura.ParcelaSeguinte.Numero]);
    }

    [Theory, ApiAutoData]
    public async Task ProcessarOutbox_Quando_FaturaJaPagaPorUmaSaida_Deve_PagarADespesaNovaPelaMesmaSaida(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        PagarFaturaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Transacao saida = await ImportarEPagarFaturaAsync(idUsuario, extrato, fatura, fatura.Completa(), compraSemAlias: fatura.CompraAVista, requisicao);
        await CadastrarAliasAsync(idUsuario, fatura.CompraAVista);

        await _api.ProcessarOutboxAsync();

        Pagamento pagamento = (await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista)).Pagamento;
        pagamento.Status.Should().Be(StatusPagamento.Pago);
        pagamento.IdTransacao.Should().Be(saida.Id);
        pagamento.DataEfetiva.Should().Be(saida.Data);
        pagamento.ValorEfetivo.Should().Be(fatura.CompraAVista.ValorAbsoluto);
    }

    [Theory, ApiAutoData]
    public async Task ProcessarOutbox_Quando_SaidaQuePagouAFaturaEstaEmTransferenciaPropria_Deve_CriarADespesaPendente(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste origem,
        ExtratoDeTeste destino,
        FaturaDeTeste fatura)
    {
        TransferenciaPropria transferencia = await _api.CadastrarETransferirAsync(cadastro, origem, destino);
        Guid idUsuario = transferencia.IdUsuario.Value;
        await ImportarFaturaComCompraSemAliasAsync(idUsuario, fatura.Completa(), compraSemAlias: fatura.CompraAVista);
        await PagarFaturaIgnorandoTransferenciaAsync(await _api.ObterTransacaoContaAsync(transferencia.IdSaida), fatura);
        await CadastrarAliasAsync(idUsuario, fatura.CompraAVista);

        await _api.ProcessarOutboxAsync();

        DespesaAdiada criada = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        criada.Pagamento.Status.Should().Be(StatusPagamento.Pendente);
        (await _api.ObterTodosAsync(db => db.Despesas)).Should().Contain(d => d.UsaTransacao(transferencia.IdSaida));
        (await _api.ObterTodosAsync(db => db.MensagensOutbox)).Should().OnlyContain(m => m.FoiProcessada);
    }

    // A empresa é cadastrada depois do pagamento, que recusaria o aporte.
    [Theory, ApiAutoData]
    public async Task ProcessarOutbox_Quando_SaidaQuePagouAFaturaPassouASerAporte_Deve_CriarADespesaPendente(
        CadastrarUsuarioRequest cadastro,
        CadastrarEmpresaRequest empresa,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        PagarFaturaRequest requisicao)
    {
        LancamentoConta linha = empresa.MontarLinhaComCnpj(extrato.Saida, extrato.Saida.Data);
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResponderConexaoAsync(extrato.ComSaida(linha));
        await _api.SincronizarComSucessoAsync(idUsuario);
        await ImportarFaturaComCompraSemAliasAsync(idUsuario, fatura.Completa(), compraSemAlias: fatura.CompraAVista);
        Transacao saida = await _api.ObterTransacaoAsync(idUsuario, linha);
        await PagarFaturaImportadaAsync(idUsuario, saida, fatura, requisicao);
        await _api.CadastrarEmpresaAsync(idUsuario, empresa);
        await CadastrarAliasAsync(idUsuario, fatura.CompraAVista);

        await _api.ProcessarOutboxAsync();

        DespesaAdiada criada = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        criada.Pagamento.Status.Should().Be(StatusPagamento.Pendente);
        (await _api.ObterTodosAsync(db => db.Despesas)).Should().Contain(d => d.UsaTransacao(saida.Id));
        (await _api.ObterTodosAsync(db => db.MensagensOutbox)).Should().OnlyContain(m => m.FoiProcessada);
    }

    // A fatura já está paga: sem o estorno antes, a repetição do pagamento pagaria a despesa nova pela mesma saída.
    [Theory, ApiAutoData]
    public async Task ProcessarOutbox_Quando_FaturaJaPagaComEstornoDaCompra_Deve_CriarADespesaEstornadaSemPagar(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        PagarFaturaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ImportarEPagarFaturaAsync(idUsuario, extrato, fatura, fatura.ComEstornoIntegral(fatura.CompraAVista), compraSemAlias: fatura.CompraAVista, requisicao);
        Transacao estorno = await _api.ObterTransacaoAsync(idUsuario, FaturaDeTeste.MontarEstornoIntegral(fatura.CompraAVista));
        await CadastrarAliasAsync(idUsuario, fatura.CompraAVista);

        await _api.ProcessarOutboxAsync();

        DespesaAdiada criada = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        criada.Cobranca!.IdTransacaoEstorno.Should().Be(estorno.Id);
        criada.Pagamento.Status.Should().Be(StatusPagamento.Estornado);
        criada.Pagamento.IdTransacao.Should().BeNull();
    }

    [Theory, ApiAutoData]
    public async Task ProcessarOutbox_Quando_FaturaJaPagaComEstornoDaParcela_Deve_CriarAParceladaEstornadaECancelarAsSeguintes(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        PagarFaturaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await ImportarEPagarFaturaAsync(idUsuario, extrato, fatura, fatura.ComEstornoIntegral(fatura.CompraParcelada), compraSemAlias: fatura.CompraParcelada, requisicao);
        Transacao estorno = await _api.ObterTransacaoAsync(idUsuario, FaturaDeTeste.MontarEstornoIntegral(fatura.CompraParcelada));
        await CadastrarAliasAsync(idUsuario, fatura.CompraParcelada);

        await _api.ProcessarOutboxAsync();

        IReadOnlyList<ParcelaDespesa> parcelas = (await _api.ObterParceladasAsync()).Single().Parcelas;
        ParcelaDespesa parcelaEstornada = parcelas.Single(p => p.NumeroParcela == fatura.Parcela.Numero);
        parcelaEstornada.Cobranca!.IdTransacaoEstorno.Should().Be(estorno.Id);
        parcelaEstornada.Pagamento.Status.Should().Be(StatusPagamento.Estornado);
        parcelaEstornada.Pagamento.IdTransacao.Should().BeNull();
        parcelas
            .Where(p => p.NumeroParcela > fatura.Parcela.Numero)
            .Should().OnlyContain(p => p.Pagamento.Status == StatusPagamento.Cancelado);
    }

    // Só o evento do outro texto, que está na fatura seguinte: o do texto da fatura paga repetiria o pagamento dela.
    [Theory, ApiAutoData]
    public async Task TratarAliasAdicionado_Quando_FaturaPagaTrouxeACompraDeOutroAlias_Deve_PagarAParcelaPelaMesmaSaida(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        TextoObrigatorio outroTexto,
        PagarFaturaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Transacao saida = await ImportarEPagarFaturaAsync(idUsuario, extrato, fatura, fatura.Completa(), compraSemAlias: fatura.CompraParcelada, requisicao);
        await _api.ImportarFaturaComSucessoAsync(idUsuario, fatura.NaFaturaSeguinte(outroTexto));
        await CadastrarAliasAsync(idUsuario, fatura.CompraParcelada);
        await AtribuirAliasBeneficiarioCompraParceladaAsync(idUsuario, fatura, outroTexto);
        AliasBeneficiarioAdicionadoEvent eventoOutroTexto = (await ListarEventosAliasAsync()).Single(e => e.TextoAlias == outroTexto);

        await TratarAsync(eventoOutroTexto);

        Pagamento pagamento = (await _api.ObterParceladasAsync()).Single().Parcelas.Single(p => p.NumeroParcela == fatura.Parcela.Numero).Pagamento;
        pagamento.Status.Should().Be(StatusPagamento.Pago);
        pagamento.IdTransacao.Should().Be(saida.Id);
        pagamento.ValorEfetivo.Should().Be(fatura.CompraParcelada.ValorAbsoluto);
    }

    [Theory, ApiAutoData]
    public async Task ProcessarOutbox_Quando_CompraDoAliasServeARecorrente_Deve_LigarADespesaNova(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        CadastrarDespesaRecorrenteRequest recorrente,
        TextoObrigatorio nomeBeneficiario)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        Guid idRecorrente = await AtribuirAliasBeneficiarioComRecorrenteAsync(idUsuario, fatura, fatura.Completa(), recorrente, nomeBeneficiario);

        DespesaAdiada criada = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        criada.IdDespesaRecorrente.Should().Be(IdDespesaRecorrente.From(idRecorrente));
        criada.LigacaoRecorrente.Should().Be(LigacaoRecorrente.Vigente);
    }

    [Theory, ApiAutoData]
    public async Task ProcessarOutbox_Quando_CompraDoAliasVeioEstornada_Deve_NaoLigarADespesaNova(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        CadastrarDespesaRecorrenteRequest recorrente,
        TextoObrigatorio nomeBeneficiario)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        await AtribuirAliasBeneficiarioComRecorrenteAsync(
            idUsuario,
            fatura,
            fatura.ComEstornoIntegral(fatura.CompraAVista),
            recorrente,
            nomeBeneficiario);

        DespesaAdiada criada = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        criada.Pagamento.Status.Should().Be(StatusPagamento.Estornado);
        criada.IdDespesaRecorrente.Should().BeNull();
    }

    /// <summary>
    /// Importa a <paramref name="fatura"/> sem o alias da <see cref="FaturaDeTeste.CompraAVista"/>, cadastra um beneficiário
    /// com a recorrente dela e só depois dá a ele o alias: quem cria e liga a despesa é a mensagem do alias.
    /// </summary>
    /// <returns>O id da recorrente.</returns>
    private async Task<Guid> AtribuirAliasBeneficiarioComRecorrenteAsync(
        Guid idUsuario,
        FaturaDeTeste cenario,
        FaturaOpenFinance fatura,
        CadastrarDespesaRecorrenteRequest recorrente,
        TextoObrigatorio nomeBeneficiario)
    {
        await ImportarFaturaComCompraSemAliasAsync(idUsuario, fatura, cenario.CompraAVista);
        IReadOnlyList<Guid> idsBeneficiarios = await _api.CadastrarBeneficiariosAsync(idUsuario, new CadastrarLoteBeneficiariosRequest
        {
            Itens = [new ItemBeneficiarioDto { Nome = nomeBeneficiario }],
        });
        IdBeneficiario idBeneficiario = IdBeneficiario.From(idsBeneficiarios[0]);
        Cartao cartaoFisico = (await _api.ObterTodosAsync(db => db.Cartoes)).Single(c => c.Sufixo == cenario.SufixoFisico);
        Guid idRecorrente = await _api.CadastrarRecorrenteNoCreditoAsync(
            idUsuario,
            idBeneficiario,
            cartaoFisico.Id,
            recorrente,
            valor: cenario.CompraAVista.Valor * -1);
        await _api.ProcessarOutboxAsync();
        await _api.AtribuirAliasAsync(idUsuario, idBeneficiario, cenario.CompraAVista.Descricao);
        await _api.ProcessarOutboxAsync();

        return idRecorrente;
    }

    /// <summary>
    /// Importa o extrato e a <paramref name="fatura"/> do <paramref name="cenario"/>, e a paga com a
    /// <see cref="ExtratoDeTeste.Saida"/>. Pagar exige alguma cobrança: todos os textos têm alias, menos o da
    /// <paramref name="compraSemAlias"/>, do cartão físico.
    /// </summary>
    /// <returns>A saída que pagou a fatura.</returns>
    private async Task<Transacao> ImportarEPagarFaturaAsync(
        Guid idUsuario,
        ExtratoDeTeste extrato,
        FaturaDeTeste cenario,
        FaturaOpenFinance fatura,
        LancamentoCartao compraSemAlias,
        PagarFaturaRequest requisicao)
    {
        await _api.ResolverEImportarExtratoAsync(idUsuario, extrato);
        await ImportarFaturaComCompraSemAliasAsync(idUsuario, fatura, compraSemAlias);
        Transacao saida = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);
        await PagarFaturaImportadaAsync(idUsuario, saida, cenario, requisicao);

        return saida;
    }

    private async Task PagarFaturaImportadaAsync(Guid idUsuario, Transacao saida, FaturaDeTeste cenario, PagarFaturaRequest requisicao)
    {
        Cartao fisico = (await _api.ObterTodosAsync(db => db.Cartoes)).Single(c => c.Sufixo == cenario.SufixoFisico);
        await _api.PagarFaturaComSucessoAsync(idUsuario, requisicao.Pagando(saida, fisico.Id, cenario.MesVencimento));
    }

    /// <summary>Importa a fatura com alias em todos os textos, menos no da <paramref name="compraSemAlias"/>.</summary>
    private async Task ImportarFaturaComCompraSemAliasAsync(Guid idUsuario, FaturaOpenFinance fatura, LancamentoCartao compraSemAlias)
    {
        await _api.ResolverCartoesFaturaAsync(idUsuario, fatura);
        await _api.ResolverBeneficiariosFaturaAsync(idUsuario, fatura, compraSemAlias);
        await _api.ImportarFaturaComSucessoAsync(idUsuario, fatura);
        await _api.ProcessarOutboxAsync();
    }

    /// <summary>
    /// Paga a fatura pelo domínio sem informar a transferência da saída, como duas requisições ao mesmo tempo fariam: a API
    /// recusa a saída que já está numa transferência.
    /// </summary>
    private Task PagarFaturaIgnorandoTransferenciaAsync(TransacaoConta saida, FaturaDeTeste fatura)
    {
        return _api.ConsultarAsync(async db =>
        {
            List<Cartao> cartoes = await db.Cartoes
                .IgnoreQueryFilters([ControleFinanceiroDbContext.FiltroUsuario])
                .ToListAsync();
            List<Despesa> despesas = await db.Despesas
                .IgnoreQueryFilters([ControleFinanceiroDbContext.FiltroUsuario])
                .ToListAsync();
            PagamentoFaturaService
                .Pagar(
                    saida,
                    cartoes.Single(c => c.Sufixo == fatura.SufixoFisico),
                    fatura.MesVencimento,
                    new CartoesUsuario(saida.IdUsuario, cartoes),
                    despesas.Where(d => d.PagamentoDoMes(fatura.MesVencimento).HasValue).ToList(),
                    despesasPagasPelaSaida: [],
                    transferenciasProprias: new TransferenciasProprias(saida.IdUsuario, transferencias: []),
                    empresasUsuario: new EmpresasUsuario(saida.IdUsuario, empresas: []))
                .Should().Succeed();

            return await db.SaveChangesAsync();
        });
    }

    /// <summary>
    /// Importa a fatura com as compras gêmeas sem nenhum alias e depois cadastra os textos dela, com os das duas gêmeas no
    /// mesmo beneficiário.
    /// </summary>
    /// <returns>A gêmea da <see cref="FaturaDeTeste.CompraParcelada"/>, com o <paramref name="outroTexto"/>.</returns>
    private async Task<LancamentoCartao> ImportarGemeasECadastrarAliasesAsync(Guid idUsuario, FaturaDeTeste fatura, TextoObrigatorio outroTexto)
    {
        FaturaOpenFinance comGemea = fatura.ComCompraParceladaGemea(outroTexto);
        LancamentoCartao gemea = comGemea.LancamentosCartao(fatura.SufixoFisico).Single(l => l.Descricao == outroTexto);
        await _api.ImportarFaturaSemBeneficiariosAsync(idUsuario, comGemea);
        await _api.ResolverBeneficiariosFaturaAsync(idUsuario, comGemea, gemea);
        await AtribuirAliasBeneficiarioCompraParceladaAsync(idUsuario, fatura, outroTexto);

        return gemea;
    }

    /// <summary>Dá o <paramref name="outroTexto"/> ao beneficiário que já tem o da <see cref="FaturaDeTeste.CompraParcelada"/>.</summary>
    private async Task AtribuirAliasBeneficiarioCompraParceladaAsync(Guid idUsuario, FaturaDeTeste fatura, TextoObrigatorio outroTexto)
    {
        Beneficiario beneficiario = (await _api.ObterTodosAsync(db => db.Beneficiarios))
            .Single(b => b.PossuiAlias(fatura.CompraParcelada.AliasTextoBeneficiario!));
        await _api.AtribuirAliasAsync(idUsuario, beneficiario.Id, outroTexto);
    }

    private async Task CadastrarAliasAsync(Guid idUsuario, LancamentoCartao compra)
    {
        string texto = compra.Descricao;
        await _api.CadastrarBeneficiariosAsync(idUsuario, new CadastrarLoteBeneficiariosRequest
        {
            Itens = [new ItemBeneficiarioDto { Alias = texto, Nome = texto }],
        });
    }

    /// <summary>Entrega de novo ao tratador cada evento de alias gravado, como numa mensagem tratada duas vezes.</summary>
    private async Task TratarDeNovoAsync()
    {
        foreach (AliasBeneficiarioAdicionadoEvent evento in await ListarEventosAliasAsync())
            await TratarAsync(evento);
    }

    private async Task<AliasBeneficiarioAdicionadoEvent[]> ListarEventosAliasAsync()
    {
        List<MensagemOutbox> mensagens = await _api.ObterTodosAsync(db => db.MensagensOutbox.Where(m => m.Tipo == "alias-beneficiario-adicionado"));

        return mensagens.Select(m => JsonSerializer.Deserialize<AliasBeneficiarioAdicionadoEvent>(m.Conteudo)!).ToArray();
    }

    private async Task TratarAsync(AliasBeneficiarioAdicionadoEvent evento)
    {
        await using AsyncServiceScope escopo = _api.ServicosWorker.CreateAsyncScope();
        await escopo.ServiceProvider
            .GetRequiredService<IEventDispatcher>()
            .DispatchAsync(evento, CancellationToken.None);
        await escopo.ServiceProvider.GetRequiredService<IUnitOfWork>().CommitAsync(CancellationToken.None);
    }
}
