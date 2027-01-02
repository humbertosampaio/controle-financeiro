using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Cartoes;
using ControleFinanceiro.Tests.Shared.Transacoes;
using SaidaDeTeste = ControleFinanceiro.Domain.Tests.Services.VinculoTransacaoServiceTests.SaidaDeTeste;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class ConciliacaoEstornosServiceTests
{
    [Theory, EstornoAutoData]
    public void Conciliar_Quando_EstornoComTextoDaCompra_Deve_EstornarADespesa(CenarioEstorno cenario, DespesaAdiada despesa, SaidaDeTeste saida)
    {
        TransacaoCartao compra = cenario.Cobrar(despesa, cenario.Importar(saida.AVista()));
        TransacaoCartao estorno = cenario.Importar(saida.AVista().MontarEstorno());

        ConciliacaoEstornos result = cenario.Conciliar(despesa);

        DeveTerSeparado(result, comCobranca: [estorno], semCobranca: []);
        despesa.Cobranca!.IdTransacao.Should().Be(compra.Id);
        despesa.Cobranca.IdTransacaoEstorno.Should().Be(estorno.Id);
        despesa.Pagamento.FoiEstornado.Should().BeTrue();
    }

    [Theory, EstornoAutoData]
    public void Conciliar_Quando_EstornoComPrefixo_Deve_EstornarADespesa(CenarioEstorno cenario, DespesaAdiada despesa, SaidaDeTeste saida)
    {
        LancamentoCartao linha = saida.AVista();
        cenario.Cobrar(despesa, cenario.Importar(linha));
        TransacaoCartao estorno = cenario.Importar(linha.MontarEstorno().ComTextos((TextoObrigatorio)$"Estorno {linha.Descricao}", contraparte: null));

        ConciliacaoEstornos result = cenario.Conciliar(despesa);

        DeveTerSeparado(result, comCobranca: [estorno], semCobranca: []);
        despesa.Cobranca!.IdTransacaoEstorno.Should().Be(estorno.Id);
    }

    [Theory, EstornoAutoData]
    public void Conciliar_Quando_EstornoDaParcela_Deve_EstornarAParcelaECancelarAsSeguintes(
        CenarioEstorno cenario,
        DespesaParcelada despesa,
        SaidaDeTeste saida)
    {
        LancamentoCartao linhaPrimeiraParcela = saida.DaCompra(despesa, numero: 1);
        cenario.Cobrar(despesa, cenario.Importar(linhaPrimeiraParcela));
        TransacaoCartao estorno = cenario.Importar(linhaPrimeiraParcela.MontarEstorno());

        ConciliacaoEstornos result = cenario.Conciliar(despesa);

        DeveTerSeparado(result, comCobranca: [estorno], semCobranca: []);
        despesa.Parcelas[0].Cobranca!.IdTransacaoEstorno.Should().Be(estorno.Id);
        ObterStatusParcelas(despesa).Should().Equal(StatusPagamento.Estornado, StatusPagamento.Cancelado, StatusPagamento.Cancelado);
    }

    [Theory, EstornoAutoData]
    public void Conciliar_Quando_EstornoDaParcelaDoMeio_Deve_ManterAAnteriorPendente(
        CenarioEstorno cenario,
        DespesaParcelada despesa,
        SaidaDeTeste saida)
    {
        cenario.CobrarEEstornar(despesa, saida.DaCompra(despesa, numero: 2));

        ObterStatusParcelas(despesa).Should().Equal(StatusPagamento.Pendente, StatusPagamento.Estornado, StatusPagamento.Cancelado);
    }

    [Theory, EstornoAutoData]
    public void Conciliar_Quando_DuasComprasIguais_Deve_NaoRegistrarOEstorno(
        CenarioEstorno cenario,
        DespesaAdiada despesa,
        DespesaAdiada outraDespesa,
        SaidaDeTeste saida)
    {
        cenario.Cobrar(despesa, cenario.Importar(saida.AVista()));
        cenario.Cobrar(outraDespesa, cenario.Importar(saida.AVista()));
        TransacaoCartao estorno = cenario.Importar(saida.AVista().MontarEstorno());

        ConciliacaoEstornos result = cenario.Conciliar(despesa, outraDespesa);

        DeveTerSeparado(result, comCobranca: [], semCobranca: [estorno]);
        despesa.Pagamento.EstaPendente.Should().BeTrue();
        outraDespesa.Pagamento.EstaPendente.Should().BeTrue();
    }

    [Theory, EstornoAutoData]
    public void Conciliar_Quando_DoisEstornosIguais_Deve_NaoRegistrarNenhum(CenarioEstorno cenario, DespesaAdiada despesa, SaidaDeTeste saida)
    {
        cenario.Cobrar(despesa, cenario.Importar(saida.AVista()));
        TransacaoCartao estorno = cenario.Importar(saida.AVista().MontarEstorno());
        TransacaoCartao outroEstorno = cenario.Importar(saida.AVista().MontarEstorno());

        ConciliacaoEstornos result = cenario.Conciliar(despesa);

        DeveTerSeparado(result, comCobranca: [], semCobranca: [estorno, outroEstorno]);
        despesa.Pagamento.EstaPendente.Should().BeTrue();
    }

    [Theory, EstornoAutoData]
    public void Conciliar_Quando_CompraIgualSemDespesa_Deve_ContarOEmpateENaoRegistrar(CenarioEstorno cenario, DespesaAdiada despesa, SaidaDeTeste saida)
    {
        cenario.Cobrar(despesa, cenario.Importar(saida.AVista()));
        cenario.Importar(saida.AVista());
        TransacaoCartao estorno = cenario.Importar(saida.AVista().MontarEstorno());

        ConciliacaoEstornos result = cenario.Conciliar(despesa);

        DeveTerSeparado(result, comCobranca: [], semCobranca: [estorno]);
        despesa.Pagamento.EstaPendente.Should().BeTrue();
    }

    [Theory, EstornoAutoData]
    public void Conciliar_Quando_CompraAindaSemDespesa_Deve_EsperarADespesa(CenarioEstorno cenario, DespesaAdiada despesa, SaidaDeTeste saida)
    {
        TransacaoCartao compra = cenario.Importar(saida.AVista());
        TransacaoCartao estorno = cenario.Importar(saida.AVista().MontarEstorno());

        ConciliacaoEstornos conciliacaoSemDespesa = cenario.Conciliar();
        cenario.Cobrar(despesa, compra);
        ConciliacaoEstornos conciliacaoComDespesa = cenario.Conciliar(despesa);

        DeveTerSeparado(conciliacaoSemDespesa, comCobranca: [], semCobranca: [estorno]);
        DeveTerSeparado(conciliacaoComDespesa, comCobranca: [estorno], semCobranca: []);
    }

    [Theory, EstornoAutoData]
    public void Conciliar_Quando_ValorParcial_Deve_NaoRegistrar(CenarioEstorno cenario, DespesaAdiada despesa, SaidaDeTeste saida)
    {
        cenario.Cobrar(despesa, cenario.Importar(saida.AVista()));
        TransacaoCartao estorno = cenario.Importar(saida.ComValor(saida.ValorPago - 0.01m));

        ConciliacaoEstornos result = cenario.Conciliar(despesa);

        DeveTerSeparado(result, comCobranca: [], semCobranca: [estorno]);
        despesa.Pagamento.EstaPendente.Should().BeTrue();
    }

    [Theory, EstornoAutoData]
    public void Conciliar_Quando_EstornoNaFaturaSeguinte_Deve_NaoRegistrar(CenarioEstorno cenario, DespesaAdiada despesa, SaidaDeTeste saida)
    {
        cenario.Cobrar(despesa, cenario.Importar(saida.AVista()));
        TransacaoCartao estorno = cenario.ImportarNaFaturaSeguinte(saida.AVista().MontarEstorno());

        ConciliacaoEstornos result = cenario.Conciliar(despesa);

        DeveTerSeparado(result, comCobranca: [], semCobranca: [estorno]);
        despesa.Pagamento.EstaPendente.Should().BeTrue();
    }

    [Theory, EstornoAutoData]
    public void Conciliar_Quando_EstornoNoOutroFinalDaFatura_Deve_NaoRegistrar(
        CenarioEstorno cenario,
        Cartao cartao,
        SufixoCartao outroSufixo,
        DespesaAdiada despesa,
        SaidaDeTeste saida)
    {
        cenario.Cobrar(despesa, cenario.Importar(saida.AVista()));
        TransacaoCartao estorno = cenario.ImportarNoFinal(cartao.OutroFinal(outroSufixo), saida.AVista().MontarEstorno());

        ConciliacaoEstornos result = cenario.Conciliar(despesa);

        DeveTerSeparado(result, comCobranca: [], semCobranca: [estorno]);
        despesa.Pagamento.EstaPendente.Should().BeTrue();
    }

    [Theory, EstornoAutoData]
    public void Conciliar_Quando_ChamadaDeNovo_Deve_NaoRegistrarNemMudarNada(CenarioEstorno cenario, DespesaAdiada despesa, SaidaDeTeste saida)
    {
        cenario.CobrarEEstornar(despesa, saida.AVista());
        Cobranca cobrancaEstornada = despesa.Cobranca!;

        ConciliacaoEstornos result = cenario.Conciliar(despesa);

        DeveTerSeparado(result, comCobranca: [], semCobranca: []);
        despesa.Cobranca.Should().Be(cobrancaEstornada);
        despesa.Pagamento.FoiEstornado.Should().BeTrue();
    }

    // A compra igual que chega depois não empata com a já estornada: o segundo estorno é dela.
    [Theory, EstornoAutoData]
    public void Conciliar_Quando_OutraCompraIgualJaEstornada_Deve_RegistrarONovoEstornoNaNovaCompra(
        CenarioEstorno cenario,
        DespesaAdiada despesaJaEstornada,
        DespesaAdiada despesa,
        SaidaDeTeste saida)
    {
        cenario.CobrarEEstornar(despesaJaEstornada, saida.AVista());
        cenario.Cobrar(despesa, cenario.Importar(saida.AVista()));
        TransacaoCartao novoEstorno = cenario.Importar(saida.AVista().MontarEstorno());

        ConciliacaoEstornos result = cenario.Conciliar(despesaJaEstornada, despesa);

        DeveTerSeparado(result, comCobranca: [novoEstorno], semCobranca: []);
        despesa.Cobranca!.IdTransacaoEstorno.Should().Be(novoEstorno.Id);
    }

    [Theory, EstornoAutoData]
    public void Conciliar_Quando_ParcelaSeguinteJaCobrada_Deve_CancelarSoASemCobranca(
        CenarioEstorno cenario,
        DespesaParcelada despesa,
        SaidaDeTeste saida)
    {
        cenario.Cobrar(despesa, cenario.ImportarNaFaturaSeguinte(saida.DaCompra(despesa, numero: 2)));

        cenario.CobrarEEstornar(despesa, saida.DaCompra(despesa, numero: 1));

        ObterStatusParcelas(despesa).Should().Equal(StatusPagamento.Estornado, StatusPagamento.Pendente, StatusPagamento.Cancelado);
    }

    [Theory, EstornoAutoData]
    public void Conciliar_Quando_ParcelaReabertaTambemEstornada_Deve_EstornarEla(
        CenarioEstorno cenario,
        DespesaParcelada despesa,
        SaidaDeTeste saida)
    {
        LancamentoCartao linhaSegundaParcela = saida.DaCompra(despesa, numero: 2);
        cenario.CobrarEEstornar(despesa, saida.DaCompra(despesa, numero: 1));
        cenario.Cobrar(despesa, cenario.ImportarNaFaturaSeguinte(linhaSegundaParcela));
        cenario.ImportarNaFaturaSeguinte(linhaSegundaParcela.MontarEstorno());

        cenario.Conciliar(despesa);

        ObterStatusParcelas(despesa).Should().Equal(StatusPagamento.Estornado, StatusPagamento.Estornado, StatusPagamento.Cancelado);
    }

    [Theory, EstornoAutoData]
    public void Conciliar_Quando_ParcelaSeguinteNasceuPaga_Deve_DeixaLaPaga(CenarioEstorno cenario, SaidaDeTeste saida, Fixture fixture)
    {
        fixture.Inject((Parcela)(3, 4));
        DespesaParcelada despesa = fixture.Create<DespesaParcelada>();
        Pagamento pagamentoNascidoPago = despesa.Parcelas[1].Pagamento;

        cenario.CobrarEEstornar(despesa, saida.DaCompra(despesa, numero: 1));

        despesa.Parcelas[1].Pagamento.Should().Be(pagamentoNascidoPago);
        ObterStatusParcelas(despesa).Should().Equal(StatusPagamento.Estornado, StatusPagamento.Pago, StatusPagamento.Cancelado, StatusPagamento.Cancelado);
    }

    [Theory, EstornoAutoData]
    public void Conciliar_Quando_ListasVazias_Deve_RetornarListasVazias(CenarioEstorno cenario)
    {
        DeveTerSeparado(cenario.Conciliar(), comCobranca: [], semCobranca: []);
    }

    private static void DeveTerSeparado(ConciliacaoEstornos conciliacao, TransacaoCartao[] comCobranca, TransacaoCartao[] semCobranca)
    {
        conciliacao.ComCobranca.Should().BeEquivalentTo(comCobranca);
        conciliacao.SemCobranca.Should().BeEquivalentTo(semCobranca);
    }

    [Theory, DomainAutoData]
    public void Conciliar_Quando_DespesaDeOutroUsuario_Deve_LancarExcecao(IdUsuario idUsuario, DespesaAdiada despesaOutroUsuario)
    {
        Action act = () => ConciliacaoEstornosService.Conciliar(idUsuario, transacoesFaturas: [], [despesaOutroUsuario]);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("despesas");
    }

    // O id vem antes do [Frozen]: só o que é pedido depois dele sai do usuário congelado.
    [Theory, DomainAutoData]
    public void Conciliar_Quando_TransacaoDeOutroUsuario_Deve_LancarExcecao(
        IdUsuario idUsuario,
        [Frozen] IdUsuario idOutroUsuario,
        CenarioEstorno cenario,
        SaidaDeTeste saida)
    {
        TransacaoCartao transacaoOutroUsuario = cenario.Importar(saida.AVista());
        transacaoOutroUsuario.IdUsuario.Should().Be(idOutroUsuario);

        Action act = () => ConciliacaoEstornosService.Conciliar(idUsuario, [transacaoOutroUsuario], despesas: []);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("transacoesFaturas");
    }

    [Theory, EstornoAutoData]
    public void ListarEstornosSemCobranca_Quando_EstornoRegistrado_Deve_FicarVazia(CenarioEstorno cenario, DespesaAdiada despesa, SaidaDeTeste saida)
    {
        TransacaoCartao compra = cenario.CobrarEEstornar(despesa, saida.AVista());

        cenario.ListarEstornosSemCobrancaNaFaturaDe(compra, despesa).Should().BeEmpty();
    }

    [Theory, EstornoAutoData]
    public void ListarEstornosSemCobranca_Quando_EstornoNaoRegistrado_Deve_TrazerSoOEstorno(CenarioEstorno cenario, DespesaAdiada despesa, SaidaDeTeste saida)
    {
        TransacaoCartao compra = cenario.Cobrar(despesa, cenario.Importar(saida.AVista()));
        TransacaoCartao estornoParcial = cenario.Importar(saida.ComValor(saida.ValorPago - 0.01m));

        cenario.ListarEstornosSemCobrancaNaFaturaDe(compra, despesa).Should().Equal(estornoParcial);
    }

    [Theory, EstornoAutoData]
    public void ListarEstornosSemCobranca_Quando_EstornoDeOutraFatura_Deve_IgnorarOEstorno(CenarioEstorno cenario, DespesaAdiada despesa, SaidaDeTeste saida)
    {
        TransacaoCartao compra = cenario.Cobrar(despesa, cenario.Importar(saida.AVista()));
        cenario.ImportarNaFaturaSeguinte(saida.AVista().MontarEstorno());

        cenario.ListarEstornosSemCobrancaNaFaturaDe(compra, despesa).Should().BeEmpty();
    }

    [Theory, EstornoAutoData]
    public void ListarEstornosSemCobranca_Quando_EstornoNoOutroFinalDaFatura_Deve_TrazerOEstorno(
        CenarioEstorno cenario,
        Cartao cartao,
        SufixoCartao outroSufixo,
        SaidaDeTeste saida)
    {
        TransacaoCartao compra = cenario.Importar(saida.AVista());
        TransacaoCartao estorno = cenario.ImportarNoFinal(cartao.OutroFinal(outroSufixo), saida.AVista().MontarEstorno());

        cenario.ListarEstornosSemCobrancaNaFaturaDe(compra).Should().Equal(estorno);
    }

    [Theory, EstornoAutoData]
    public void ListarEstornosSemCobranca_Quando_EstornoNoCartaoDeOutraFatura_Deve_IgnorarOEstorno(
        CenarioEstorno cenario,
        Cartao cartao,
        SufixoCartao outroSufixo,
        DiaVencimentoCartao outroVencimento,
        SaidaDeTeste saida)
    {
        TransacaoCartao compra = cenario.Importar(saida.AVista());
        Cartao cartaoOutraFatura = cartao.OutroFinal(outroSufixo, CicloFatura.Criar(outroVencimento, cartao.CicloFatura.DiaFechamento));
        cenario.ImportarNoFinal(cartaoOutraFatura, saida.AVista().MontarEstorno());

        cenario.ListarEstornosSemCobrancaNaFaturaDe(compra).Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void ListarEstornosSemCobranca_Quando_DespesaDeOutroUsuario_Deve_LancarExcecao(IdUsuario idUsuario, Cartao cartao, DespesaAdiada despesaOutroUsuario)
    {
        FaturaCartao fatura = FaturaCartao.DoCartao(cartao.Id, cartao.MontarCartoesUsuario(), despesaOutroUsuario.MesReferencia);

        Action act = () => ConciliacaoEstornosService.ListarEstornosSemCobranca(idUsuario, fatura, transacoesFaturas: [], [despesaOutroUsuario]);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("despesasCobradas");
    }

    // O id vem antes do [Frozen]: só o que é pedido depois dele sai do usuário congelado.
    [Theory, DomainAutoData]
    public void ListarEstornosSemCobranca_Quando_TransacaoDeOutroUsuario_Deve_LancarExcecao(
        IdUsuario idUsuario,
        [Frozen] IdUsuario idOutroUsuario,
        Cartao cartao,
        CenarioEstorno cenario,
        SaidaDeTeste saida)
    {
        TransacaoCartao transacaoOutroUsuario = cenario.Importar(saida.AVista());
        transacaoOutroUsuario.IdUsuario.Should().Be(idOutroUsuario);
        FaturaCartao fatura = FaturaCartao.DoCartao(cartao.Id, cartao.MontarCartoesUsuario(), transacaoOutroUsuario.MesVencimentoFatura);

        Action act = () => ConciliacaoEstornosService.ListarEstornosSemCobranca(idUsuario, fatura, [transacaoOutroUsuario], despesasCobradas: []);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("transacoesFaturas");
    }

    private static IEnumerable<StatusPagamento> ObterStatusParcelas(DespesaParcelada despesa) => despesa.Parcelas.Select(p => p.Pagamento.Status);

    /// <summary>Tudo sai do mesmo usuário e do mesmo cartão, e a parcelada nasce na primeira de 3 parcelas, com todas pendentes.</summary>
    private sealed class EstornoAutoDataAttribute : UsuarioUnicoAutoDataAttribute
    {
        public EstornoAutoDataAttribute()
            : base(fixture =>
            {
                fixture.Freeze<Cartao>();
                fixture.Register(() => (Parcela)(1, 3));
            })
        {
        }
    }
}
