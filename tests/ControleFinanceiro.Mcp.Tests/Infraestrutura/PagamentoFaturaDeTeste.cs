using AutoFixture;
using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Infrastructure.Persistence;
using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.Tests.Shared.Respostas;
using CSharpFunctionalExtensions;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Protocol;

namespace ControleFinanceiro.Mcp.Tests.Infraestrutura;

/// <summary>
/// Monta no banco o cenário das ferramentas do pagamento da fatura, do usuário do servidor: um cartão, despesas adiadas
/// cobradas por compras dele e uma saída da conta que paga a fatura. Tudo sai na mesma data, então as compras caem na
/// mesma fatura. Gravado ou não, o que vale é o que se lê de volta do banco.
/// </summary>
internal sealed class PagamentoFaturaDeTeste
{
    private readonly ServidorMcpFixture _servidor;
    private readonly BancoDeTeste _banco;
    private readonly VinculoDeTeste _vinculo;

    public PagamentoFaturaDeTeste(ServidorMcpFixture servidor)
    {
        _servidor = servidor;
        _banco = new BancoDeTeste(servidor);
        _vinculo = new VinculoDeTeste(servidor);
    }

    /// <summary>Um cartão do usuário do servidor, uma adiada cobrada por uma compra dele e uma saída da conta.</summary>
    public Task<FaturaDeTeste> GravarAsync(IFixture fixture)
    {
        fixture.Freeze<DateOnly>();
        return GravarAsync(fixture, fixture.Create<LancamentoConta>().SemCategoria().ComoSaida());
    }

    /// <summary>Como o outro, com a saída do caso.</summary>
    public async Task<FaturaDeTeste> GravarAsync(IFixture fixture, LancamentoConta linhaSaida)
    {
        fixture.Inject(_servidor.Usuario.Id);
        fixture.Freeze<DateOnly>();
        Cartao cartao = fixture.Freeze<Cartao>();

        DespesaAdiada adiada = await GravarAdiadaCobradaAsync(fixture, cartao);
        Transacao saida = await _vinculo.GravarExtratoAsync(fixture, linhaSaida);

        return new FaturaDeTeste(cartao, adiada, saida);
    }

    /// <summary>
    /// Uma compra à vista no cartão, gravada como uma fatura importada, e a adiada que ela cobra, pendente. Chamada depois
    /// do <see cref="GravarAsync"/>, a compra cai na mesma fatura.
    /// </summary>
    public async Task<DespesaAdiada> GravarAdiadaCobradaAsync(IFixture fixture, Cartao cartao)
    {
        TransacaoCartao compra = await GravarCompraAVistaAsync(fixture, cartao);
        (DespesaAdiada adiada, Beneficiario beneficiario) = CobrarAdiada(fixture, cartao, compra);

        await _banco.GravarDespesaAsync(adiada, beneficiario);
        return adiada;
    }

    /// <summary>
    /// Uma compra à vista no cartão, o estorno integral dela na mesma fatura e a adiada que ela cobrou, já estornada, como a
    /// conciliação dos estornos a deixaria.
    /// </summary>
    public async Task<DespesaAdiada> GravarAdiadaEstornadaAsync(IFixture fixture, Cartao cartao)
    {
        (TransacaoCartao compra, TransacaoCartao estorno) = await GravarCompraEEstornoAsync(fixture, cartao);
        (DespesaAdiada adiada, Beneficiario beneficiario) = CobrarAdiada(fixture, cartao, compra);
        ConciliacaoEstornosService.Conciliar(cartao.IdUsuario, [compra, estorno], [adiada]).ComCobranca.Should().ContainSingle();

        await _banco.GravarDespesaAsync(adiada, beneficiario);
        return adiada;
    }

    /// <summary>
    /// Um cartão do usuário do servidor, uma compra à vista nele, o estorno integral dela na mesma fatura e uma adiada
    /// pendente que ainda espera a compra.
    /// </summary>
    public async Task<(TransacaoCartao Compra, TransacaoCartao Estorno, DespesaAdiada Adiada)> GravarCompraEstornadaEDespesaPrevistaAsync(IFixture fixture)
    {
        fixture.Inject(_servidor.Usuario.Id);
        Cartao cartao = fixture.Create<Cartao>();
        (TransacaoCartao compra, TransacaoCartao estorno) = await GravarCompraEEstornoAsync(fixture, cartao);
        (DespesaAdiada adiada, Beneficiario beneficiario) = MontarAdiada(fixture, cartao, compra, cartao.ObterVencimentoNoMes(compra.Data));

        await _banco.GravarDespesaAsync(adiada, beneficiario);
        return (compra, estorno, adiada);
    }

    /// <summary>
    /// Como o <see cref="GravarCompraEstornadaEDespesaPrevistaAsync"/>, com a adiada só prevista por uma recorrente no cartão,
    /// sem linha gravada.
    /// </summary>
    public async Task<(TransacaoCartao Compra, TransacaoCartao Estorno, DespesaAdiada Prevista)> GravarCompraEstornadaERecorrenteAsync(IFixture fixture)
    {
        fixture.Inject(_servidor.Usuario.Id);
        Cartao cartao = fixture.Create<Cartao>();
        (TransacaoCartao compra, TransacaoCartao estorno) = await GravarCompraEEstornoAsync(fixture, cartao);
        DespesaRecorrente recorrente = await _banco.GravarRecorrenteNoCreditoAsync(fixture, cartao);

        return (compra, estorno, ProjecaoDespesasRecorrentesService.ProjetarComPagamentoAdiado(recorrente, cartao, compra.MesDespesa));
    }

    /// <summary>
    /// Um cartão do usuário do servidor, uma compra à vista nele e a adiada que uma recorrente no cartão prevê para a fatura da
    /// compra, sem linha gravada.
    /// </summary>
    public async Task<(Cartao Cartao, TransacaoCartao Compra, DespesaAdiada Prevista)> GravarCompraERecorrenteAsync(IFixture fixture)
    {
        fixture.Inject(_servidor.Usuario.Id);
        Cartao cartao = fixture.Create<Cartao>();
        TransacaoCartao compra = await GravarCompraAVistaAsync(fixture, cartao);
        DespesaRecorrente recorrente = await _banco.GravarRecorrenteNoCreditoAsync(fixture, cartao);

        return (cartao, compra, ProjecaoDespesasRecorrentesService.ProjetarComPagamentoAdiado(recorrente, cartao, compra.MesDespesa));
    }

    /// <summary>
    /// Uma fatura importada sem compras e uma recorrente no cartão dela, cuja despesa do mês, sem linha gravada, fica a conferir.
    /// </summary>
    /// <returns>O mês em que a fatura vence.</returns>
    public async Task<MesReferencia> GravarFaturaERecorrenteAConferirAsync(IFixture fixture)
    {
        fixture.Inject(_servidor.Usuario.Id);
        fixture.Inject(fixture.Create<DateTimeOffset>().ToUniversalTime());
        Cartao cartao = fixture.Freeze<Cartao>();
        ImportacaoFatura importacao = fixture.Create<ImportacaoFatura>();
        await _banco.GravarFaturaAsync(cartao, importacao, lancamentos: []);
        await _banco.GravarRecorrenteNoCreditoAsync(fixture, cartao);

        return importacao.Vencimento.Mes;
    }

    /// <summary>
    /// Uma compra da fatura importada, já ligada a uma recorrente no cartão, e a despesa que a recorrente previa para o mês e
    /// cujo lugar a compra ocupou.
    /// </summary>
    public async Task<DespesaAdiada> GravarCompraLigadaAsync(IFixture fixture)
    {
        fixture.Inject(_servidor.Usuario.Id);
        fixture.Inject(fixture.Create<DateTimeOffset>().ToUniversalTime());
        Cartao cartao = fixture.Freeze<Cartao>();
        ImportacaoFatura importacao = fixture.Create<ImportacaoFatura>();
        ReaisPositivo valor = fixture.Freeze<ReaisPositivo>();
        LancamentoCartao linha = fixture.Create<LancamentoCartao>().SemCategoria();
        LancamentoCartao compraAVista = linha.NaFatura(linha.Data, parcela: null).NoCartaoComValor(-valor);
        TransacaoCartao compra = (await _banco.GravarFaturaAsync(cartao, importacao, [compraAVista])).Single();
        DespesaRecorrente recorrente = await _banco.GravarRecorrenteNoCreditoAsync(fixture, cartao);
        await _banco.GravarDespesaLigadaAsync(recorrente, cartao, importacao, compra);

        return ProjecaoDespesasRecorrentesService.ProjetarComPagamentoAdiado(recorrente, cartao, importacao.Vencimento.Mes);
    }

    /// <summary>
    /// Um cartão do usuário do servidor, a fatura dele importada com duas compras de mesmo texto, feitas no mês anterior ao
    /// do vencimento, e uma adiada pendente que a primeira pode cobrar.
    /// </summary>
    public async Task<(TransacaoCartao Compra, DespesaAdiada Adiada)> GravarComprasIguaisMesAnteriorEDespesaPrevistaAsync(IFixture fixture)
    {
        fixture.Inject(_servidor.Usuario.Id);
        Cartao cartao = fixture.Create<Cartao>();
        LancamentoCartao linha = fixture.Create<LancamentoConta>().SemCategoria().ComoSaida().NoCartao();
        MesReferencia mesCompra = linha.Data;
        VencimentoFatura vencimento = cartao.ObterVencimentoNoMes(mesCompra.Posterior());
        IReadOnlyList<TransacaoCartao> compras = await GravarLinhasAsync(
            fixture,
            cartao,
            vencimento,
            [linha, linha.ComIdentidade(fixture.Create<IdentidadeLancamento>())]);
        (DespesaAdiada adiada, Beneficiario beneficiario) = MontarAdiada(fixture, cartao, compras[0], vencimento);

        await _banco.GravarDespesaAsync(adiada, beneficiario);
        return (compras[0], adiada);
    }

    /// <summary>Uma entrada na fatura do cartão que não devolve nenhuma compra dela.</summary>
    public async Task GravarEstornoSemCobrancaAsync(IFixture fixture, Cartao cartao) =>
        await GravarLinhaAsync(fixture, cartao, fixture.Create<LancamentoConta>().SemCategoria().ComoEntrada().NoCartao());

    /// <summary>Uma adiada do cartão, com beneficiário próprio, cobrada pela compra. Nada é gravado.</summary>
    private static (DespesaAdiada Adiada, Beneficiario Beneficiario) CobrarAdiada(IFixture fixture, Cartao cartao, TransacaoCartao compra)
    {
        (DespesaAdiada adiada, Beneficiario beneficiario) = MontarAdiada(fixture, cartao, compra, cartao.ObterVencimentoNoMes(compra.Data));
        VinculoTransacaoService.Vincular(compra, adiada, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(adiada.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(adiada.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(adiada.IdUsuario, empresas: []), cartoesDoUsuario: cartao.MontarCartoesUsuario(), refazerVinculoDesfeito: false).Should().Succeed();

        return (adiada, beneficiario);
    }

    /// <summary>Uma adiada do cartão, com beneficiário próprio, na data da compra e na fatura do vencimento, sem cobrança. Nada é gravado.</summary>
    private static (DespesaAdiada Adiada, Beneficiario Beneficiario) MontarAdiada(
        IFixture fixture,
        Cartao cartao,
        TransacaoCartao compra,
        VencimentoFatura vencimento)
    {
        TextoObrigatorio descricao = fixture.Create<TextoObrigatorio>();
        Beneficiario beneficiario = new BeneficiariosUsuario(cartao.IdUsuario, beneficiarios: [])
            .Resolver([new BeneficiarioNovo(descricao, alias: null)])
            .Value[0];
        DespesaAdiada adiada = DespesaAdiada.Criar(
            cartao.IdUsuario,
            beneficiario.Id,
            descricao,
            idCategoria: null,
            compra.Data,
            fixture.Create<ReaisNaoNegativo>(),
            cartao.Id,
            vencimento);

        return (adiada, beneficiario);
    }

    /// <summary>Um cartão do usuário do servidor e a fatura dele importada com uma compra à vista, sem despesa que ela cobre.</summary>
    public async Task<Transacao> GravarCompraSemCobrancaAsync(IFixture fixture)
    {
        fixture.Inject(_servidor.Usuario.Id);
        return await GravarCompraAVistaAsync(fixture, fixture.Create<Cartao>());
    }

    /// <summary>
    /// Um cartão do usuário do servidor e a fatura dele importada com a primeira parcela de uma compra em três, que cobra a
    /// primeira parcela da despesa parcelada criada por ela. As outras duas ficam pendentes, sem cobrança, nos meses
    /// seguintes.
    /// </summary>
    public async Task<(TransacaoCartao Compra, DespesaParcelada Parcelada)> GravarParceladaCobradaAsync(IFixture fixture)
    {
        fixture.Inject(_servidor.Usuario.Id);
        Cartao cartao = fixture.Create<Cartao>();
        LancamentoCartao compra = fixture.Create<LancamentoConta>().SemCategoria().ComoSaida().NoCartao();
        LancamentoCartao primeiraParcela = LancamentoCartao.Criar(
            compra.Data,
            hora: null,
            compra.Valor,
            compra.Descricao,
            contraparte: null,
            (Parcela)(1, 3),
            categoriaBanco: null,
            compra.Identidade);

        // O Postgres só grava o instante em UTC, como o TimeProvider da aplicação o dá.
        ImportacaoFatura importacao = ImportacaoFactory
            .Registrar(
                cartao,
                cartoesUsuario: cartao.MontarCartoesUsuario(),
                importacoesFaturaMes: [],
                fixture.Create<Periodo>(),
                cartao.ObterVencimentoNoMes(primeiraParcela.PrimeiroMesVencimentoPossivel),
                lidas: 1,
                pagamentosAnteriores: [],
                fixture.Create<DateTimeOffset>().ToUniversalTime())
            .Value;

        return await _banco.GravarFaturaComParceladaCobradaAsync(cartao, importacao, primeiraParcela);
    }

    /// <summary>
    /// Um cartão do usuário do servidor, a fatura dele importada com uma compra de 100,00 e uma saída da conta de 100,00 no
    /// dia do vencimento: o candidato único a pagamento da fatura.
    /// </summary>
    public Task<CandidatoPagamentoFaturaGravado> GravarCandidatoPagamentoFaturaAsync(IFixture fixture) =>
        GravarCandidatoPagamentoFaturaAsync(fixture, fixture.Create<LancamentoConta>());

    /// <summary>Como o outro, com a saída da linha do caso, na data e no valor da fatura.</summary>
    public async Task<CandidatoPagamentoFaturaGravado> GravarCandidatoPagamentoFaturaAsync(IFixture fixture, LancamentoConta linhaSaida)
    {
        fixture.Inject(_servidor.Usuario.Id);
        Cartao cartao = fixture.Create<Cartao>();
        VencimentoFatura vencimento = cartao.ObterVencimentoNoMes(fixture.Create<MesReferencia>());
        await GravarFaturaImportadaAsync(fixture, cartao, vencimento, valorCompra: -100m);
        Transacao saida = await _vinculo.GravarExtratoAsync(fixture, linhaSaida.NaContaComValor(vencimento, valor: -100m));

        return new CandidatoPagamentoFaturaGravado(cartao, vencimento, saida);
    }

    /// <summary>
    /// A fatura do cartão importada com o vencimento informado e uma compra no valor do caso, sem despesa que ela cobre.
    /// </summary>
    public async Task GravarFaturaImportadaAsync(IFixture fixture, Cartao cartao, VencimentoFatura vencimento, decimal valorCompra)
    {
        // O Postgres só grava o instante em UTC, como o TimeProvider da aplicação o dá.
        ImportacaoFatura importacao = ImportacaoFactory
            .Registrar(
                cartao,
                cartoesUsuario: cartao.MontarCartoesUsuario(),
                importacoesFaturaMes: [],
                fixture.Create<Periodo>(),
                vencimento,
                lidas: 1,
                pagamentosAnteriores: [],
                fixture.Create<DateTimeOffset>().ToUniversalTime())
            .Value;
        await _banco.GravarFaturaAsync(cartao, importacao, [fixture.Create<LancamentoCartao>().NoCartaoComValor(valorCompra)]);
    }

    /// <summary>Paga a fatura pelas duas etapas, como outra conversa faria antes da chamada do teste.</summary>
    public async Task PagarAsync(Transacao saida, Cartao cartao, MesReferencia mesVencimento)
    {
        CallToolResult previa = await _servidor.ClienteMcp.PreverPagamentoFaturaAsync(saida.Id.Value, cartao.Id.Value, mesVencimento);
        string resumo = new PagamentoFaturaLido(previa.Json).Resumo;

        CallToolResult resultado = await _servidor.ClienteMcp.ConfirmarPagamentoFaturaAsync(saida.Id.Value, cartao.Id.Value, mesVencimento, resumo);
        resultado.Json.Should().NotContainKey("erro");
    }

    /// <summary>Grava só o <see cref="PagamentoFatura"/>: nenhuma despesa fica paga pela saída.</summary>
    /// <param name="cartao">Um cartão já gravado.</param>
    public async Task RegistrarPagamentoAsync(Transacao saida, Cartao cartao, MesReferencia mesVencimento)
    {
        PagamentosFaturas pagamentosFaturas = cartao.MontarPagamentosFaturas(mesVencimento, saida.Id, saida.Data);

        await using ControleFinanceiroDbContext dbContext = _servidor.CriarDbContext(saida.IdUsuario);
        await dbContext.PagamentosFaturas.AddRangeAsync(pagamentosFaturas.Criados);
        await dbContext.SaveChangesAsync();
    }

    public async Task DeveEstarPendenteAsync(DespesaAdiada despesa)
    {
        Pagamento pagamento = await LerPagamentoAsync(despesa);
        pagamento.Status.Should().Be(StatusPagamento.Pendente);
    }

    public async Task DeveEstarPagaPelaSaidaAsync(DespesaAdiada despesa, Transacao saida)
    {
        Pagamento pagamento = await LerPagamentoAsync(despesa);
        pagamento.Status.Should().Be(StatusPagamento.Pago);
        pagamento.IdTransacao.Should().Be(saida.Id);
    }

    /// <summary>Os pagamentos de fatura gravados do usuário do servidor.</summary>
    public async Task<PagamentosFaturas> LerPagamentosFaturasAsync()
    {
        await using ControleFinanceiroDbContext dbContext = _servidor.CriarDbContext(_servidor.Usuario.Id);
        return new PagamentosFaturas(_servidor.Usuario.Id, await dbContext.PagamentosFaturas.AsNoTracking().ToArrayAsync());
    }

    /// <summary>O pagamento da despesa no mês dela, com as faturas pagas que estão gravadas.</summary>
    private async Task<Pagamento> LerPagamentoAsync(DespesaAdiada despesa)
    {
        Despesa gravada = await _banco.LerDespesaAsync(despesa);
        return gravada.ObterNoMes(despesa.MesReferencia, await LerPagamentosFaturasAsync()).Pagamento;
    }

    /// <summary>Uma compra à vista no cartão, gravada como uma fatura importada, com o vencimento do mês dela.</summary>
    private async Task<TransacaoCartao> GravarCompraAVistaAsync(IFixture fixture, Cartao cartao) =>
        await GravarLinhaAsync(fixture, cartao, fixture.Create<LancamentoConta>().SemCategoria().ComoSaida().NoCartao());

    /// <summary>Uma compra à vista no cartão e o estorno integral dela, gravados na mesma fatura.</summary>
    private async Task<(TransacaoCartao Compra, TransacaoCartao Estorno)> GravarCompraEEstornoAsync(IFixture fixture, Cartao cartao)
    {
        LancamentoCartao linha = fixture.Create<LancamentoConta>().SemCategoria().ComoSaida().NoCartao();
        TransacaoCartao compra = await GravarLinhaAsync(fixture, cartao, linha);
        TransacaoCartao estorno = await GravarLinhaAsync(fixture, cartao, linha.MontarEstorno().ComIdentidade(fixture.Create<IdentidadeLancamento>()));

        return (compra, estorno);
    }

    /// <summary>A linha no cartão, gravada como uma fatura importada, com o vencimento do mês dela.</summary>
    private async Task<TransacaoCartao> GravarLinhaAsync(IFixture fixture, Cartao cartao, LancamentoCartao linha) =>
        (await GravarLinhasAsync(fixture, cartao, cartao.ObterVencimentoNoMes(linha.Data), [linha])).Single();

    /// <summary>As linhas no cartão, gravadas como uma fatura importada com o vencimento.</summary>
    private async Task<IReadOnlyList<TransacaoCartao>> GravarLinhasAsync(
        IFixture fixture,
        Cartao cartao,
        VencimentoFatura vencimento,
        IReadOnlyList<LancamentoCartao> linhas)
    {
        // O Postgres só grava o instante em UTC, como o TimeProvider da aplicação o dá.
        ImportacaoFatura importacao = ImportacaoFactory
            .Registrar(
                cartao,
                cartoesUsuario: cartao.MontarCartoesUsuario(),
                importacoesFaturaMes: [],
                fixture.Create<Periodo>(),
                vencimento,
                lidas: linhas.Count,
                pagamentosAnteriores: [],
                fixture.Create<DateTimeOffset>().ToUniversalTime())
            .Value;
        return await _banco.GravarFaturaAsync(cartao, importacao, linhas);
    }
}

/// <summary>O que o <see cref="PagamentoFaturaDeTeste.GravarAsync"/> gravou.</summary>
/// <param name="Adiada">A despesa cobrada e pendente, no mês de vencimento da fatura.</param>
/// <param name="Saida">A saída da conta que pode pagar a fatura.</param>
internal sealed record FaturaDeTeste(Cartao Cartao, DespesaAdiada Adiada, Transacao Saida);

/// <summary>O que o <see cref="PagamentoFaturaDeTeste.GravarCandidatoPagamentoFaturaAsync"/> gravou.</summary>
/// <param name="Vencimento">O vencimento real da fatura, o que a importação gravou.</param>
/// <param name="Saida">A saída da conta com o valor do total da fatura, no dia do vencimento.</param>
internal sealed record CandidatoPagamentoFaturaGravado(Cartao Cartao, VencimentoFatura Vencimento, Transacao Saida);
