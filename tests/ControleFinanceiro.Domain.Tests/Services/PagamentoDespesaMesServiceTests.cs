using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;
using SaidaConta = ControleFinanceiro.Domain.Tests.PagamentosFatura.PagamentosFaturasTests.SaidaConta;
using SaidaDeTeste = ControleFinanceiro.Domain.Tests.Services.VinculoTransacaoServiceTests.SaidaDeTeste;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class PagamentoDespesaMesServiceTests
{
    /// <summary>A parcela da fatura que criou a compra: as anteriores nascem pagas, e ela e as seguintes, pendentes.</summary>
    private const int NumeroPrimeiraParcelaPendente = 3;

    [Theory, FaturaCobertaAutoData]
    public void Obter_Quando_AdiadaCobradaEmCartaoCoberto_Deve_SairPagaPelaSaidaComOValorCobrado(
        Cartao cartao,
        DespesaAdiada despesa,
        CenarioEstorno cenario,
        SaidaDeTeste compra,
        SaidaConta saida)
    {
        cenario.Cobrar(despesa, cenario.Importar(compra.AVista()));

        Maybe<Pagamento> result = PagamentoDespesaMesService.Obter(despesa, despesa.MesReferencia, Cobrir(cartao, despesa.MesReferencia, saida));

        result.Should().HaveValue(despesa.Pagamento.PagarCom(saida.Id, saida.Data, compra.ValorPago));
    }

    [Theory, FaturaCobertaAutoData]
    public void Obter_Quando_AdiadaCobradaEmCartaoCoberto_Deve_DeixarADespesaPendente(
        Cartao cartao,
        DespesaAdiada despesa,
        CenarioEstorno cenario,
        SaidaDeTeste compra,
        SaidaConta saida)
    {
        cenario.Cobrar(despesa, cenario.Importar(compra.AVista()));
        Pagamento pagamentoAntes = despesa.Pagamento;

        PagamentoDespesaMesService.Obter(despesa, despesa.MesReferencia, Cobrir(cartao, despesa.MesReferencia, saida));

        despesa.Pagamento.Should().Be(pagamentoAntes);
        despesa.Pagamento.EstaPendente.Should().BeTrue();
    }

    [Theory, FaturaCobertaAutoData]
    public void Obter_Quando_ParcelaDoMesCobradaEmCartaoCoberto_Deve_SairPagaPelaSaidaComOValorCobrado(
        Cartao cartao,
        DespesaParcelada despesa,
        CenarioEstorno cenario,
        SaidaDeTeste compra,
        SaidaConta saida)
    {
        cenario.Cobrar(despesa, cenario.Importar(compra.DaCompra(despesa, NumeroPrimeiraParcelaPendente)));
        ParcelaDespesa parcela = ObterParcela(despesa, NumeroPrimeiraParcelaPendente);
        Pagamento pagamentoAntes = parcela.Pagamento;

        Maybe<Pagamento> result = PagamentoDespesaMesService.Obter(despesa, parcela.MesReferencia, Cobrir(cartao, parcela.MesReferencia, saida));

        result.Should().HaveValue(pagamentoAntes.PagarCom(saida.Id, saida.Data, compra.ValorPago));
        parcela.Pagamento.Should().Be(pagamentoAntes);
        parcela.Pagamento.EstaPendente.Should().BeTrue();
    }

    [Theory, FaturaCobertaAutoData]
    public void Obter_Quando_ParcelaDoMesSeguinteAoCoberto_Deve_ContinuarPendente(
        Cartao cartao,
        DespesaParcelada despesa,
        CenarioEstorno cenario,
        SaidaDeTeste compra,
        SaidaDeTeste compraSeguinte,
        SaidaConta saida)
    {
        cenario.Cobrar(despesa, cenario.Importar(compra.DaCompra(despesa, NumeroPrimeiraParcelaPendente)));
        cenario.Cobrar(despesa, cenario.Importar(compraSeguinte.DaCompra(despesa, NumeroPrimeiraParcelaPendente + 1)));
        ParcelaDespesa parcelaCoberta = ObterParcela(despesa, NumeroPrimeiraParcelaPendente);
        ParcelaDespesa parcelaSeguinte = ObterParcela(despesa, NumeroPrimeiraParcelaPendente + 1);

        Maybe<Pagamento> result = PagamentoDespesaMesService.Obter(
            despesa, parcelaSeguinte.MesReferencia, Cobrir(cartao, parcelaCoberta.MesReferencia, saida));

        result.Should().HaveValue(parcelaSeguinte.Pagamento);
        result.Value.EstaPendente.Should().BeTrue();
    }

    [Theory, FaturaCobertaAutoData]
    public void Obter_Quando_AdiadaSemCobranca_Deve_ContinuarPendente(Cartao cartao, DespesaAdiada despesa, SaidaConta saida)
    {
        Maybe<Pagamento> result = PagamentoDespesaMesService.Obter(despesa, despesa.MesReferencia, Cobrir(cartao, despesa.MesReferencia, saida));

        result.Should().HaveValue(despesa.Pagamento);
        result.Value.EstaPendente.Should().BeTrue();
    }

    [Theory, FaturaCobertaAutoData]
    public void Obter_Quando_AdiadaEstornada_Deve_ContinuarEstornada(
        Cartao cartao,
        DespesaAdiada despesa,
        CenarioEstorno cenario,
        SaidaDeTeste compra,
        SaidaConta saida)
    {
        cenario.CobrarEEstornar(despesa, compra.AVista());

        Maybe<Pagamento> result = PagamentoDespesaMesService.Obter(despesa, despesa.MesReferencia, Cobrir(cartao, despesa.MesReferencia, saida));

        result.Should().HaveValue(despesa.Pagamento);
        result.Value.FoiEstornado.Should().BeTrue();
    }

    [Theory, FaturaCobertaAutoData]
    public void Obter_Quando_ParcelaCancelada_Deve_ContinuarCancelada(
        Cartao cartao,
        DespesaParcelada despesa,
        CenarioEstorno cenario,
        SaidaDeTeste compra,
        SaidaConta saida)
    {
        cenario.CobrarEEstornar(despesa, compra.DaCompra(despesa, NumeroPrimeiraParcelaPendente));
        ParcelaDespesa parcelaCancelada = ObterParcela(despesa, NumeroPrimeiraParcelaPendente + 1);

        Maybe<Pagamento> result = PagamentoDespesaMesService.Obter(despesa, parcelaCancelada.MesReferencia, Cobrir(cartao, parcelaCancelada.MesReferencia, saida));

        result.Should().HaveValue(parcelaCancelada.Pagamento);
        result.Value.FoiCancelado.Should().BeTrue();
    }

    [Theory, FaturaCobertaAutoData]
    public void Obter_Quando_ParcelaNascidaPagaECobrada_Deve_ContinuarPagaSemTransacao(
        Cartao cartao,
        DespesaParcelada despesa,
        CenarioEstorno cenario,
        SaidaDeTeste compra,
        SaidaConta saida)
    {
        cenario.Cobrar(despesa, cenario.Importar(compra.DaCompra(despesa, numero: 1)));
        ParcelaDespesa parcelaNascidaPaga = ObterParcela(despesa, numero: 1);

        Maybe<Pagamento> result = PagamentoDespesaMesService.Obter(despesa, parcelaNascidaPaga.MesReferencia, Cobrir(cartao, parcelaNascidaPaga.MesReferencia, saida));

        result.Should().HaveValue(parcelaNascidaPaga.Pagamento);
        result.Value.EstaPago.Should().BeTrue();
        result.Value.FoiPagoPorTransacao.Should().BeFalse();
    }

    [Theory, FaturaCobertaAutoData]
    public void Obter_Quando_DespesaSimples_Deve_ContinuarPendente(Cartao cartao, DespesaSimples despesa, SaidaConta saida)
    {
        Maybe<Pagamento> result = PagamentoDespesaMesService.Obter(despesa, despesa.MesReferencia, Cobrir(cartao, despesa.MesReferencia, saida));

        result.Should().HaveValue(despesa.Pagamento);
        result.Value.EstaPendente.Should().BeTrue();
    }

    [Theory, FaturaCobertaAutoData]
    public void Obter_Quando_CartaoForaDoPagamento_Deve_ContinuarPendente(
        Cartao cartao,
        DespesaAdiada despesa,
        CenarioEstorno cenario,
        SaidaDeTeste compra,
        SaidaConta saida)
    {
        cenario.Cobrar(despesa, cenario.Importar(compra.AVista()));

        Maybe<Pagamento> result = PagamentoDespesaMesService.Obter(
            despesa, despesa.MesReferencia, Cobrir(cartao.EmOutroBanco(), despesa.MesReferencia, saida));

        result.Should().HaveValue(despesa.Pagamento);
        result.Value.EstaPendente.Should().BeTrue();
    }

    [Theory, FaturaCobertaAutoData]
    public void Obter_Quando_AdiadaDeOutroMes_Deve_RetornarVazio(
        Cartao cartao,
        DespesaAdiada despesa,
        CenarioEstorno cenario,
        SaidaDeTeste compra,
        SaidaConta saida)
    {
        cenario.Cobrar(despesa, cenario.Importar(compra.AVista()));
        MesReferencia mesSeguinte = despesa.MesReferencia.Posterior();

        PagamentoDespesaMesService.Obter(despesa, mesSeguinte, Cobrir(cartao, mesSeguinte, saida)).Should().HaveNoValue();
    }

    [Theory, DomainAutoData]
    public void Obter_Quando_PagamentosDeOutroUsuario_Deve_LancarExcecao(DespesaAdiada despesa, IdUsuario idOutroUsuario)
    {
        PagamentosFaturas pagamentosOutroUsuario = new(idOutroUsuario, pagamentos: []);

        Action act = () => PagamentoDespesaMesService.Obter(despesa, despesa.MesReferencia, pagamentosOutroUsuario);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("pagamentosFaturas");
    }

    private static ParcelaDespesa ObterParcela(DespesaParcelada despesa, int numero) => despesa.Parcelas.Single(p => p.NumeroParcela == numero);

    /// <summary>Os pagamentos do usuário, com um só: o da fatura do cartão que vence no mês.</summary>
    private static PagamentosFaturas Cobrir(Cartao cartao, MesReferencia mesVencimento, SaidaConta saida)
    {
        PagamentosFaturas pagamentos = new(cartao.IdUsuario, pagamentos: []);
        FaturaCartao fatura = FaturaCartao.DoCartao(cartao.Id, cartao.MontarCartoesUsuario(), mesVencimento);
        pagamentos.Registrar(saida.Id, saida.Data, fatura).Should().Succeed();

        return pagamentos;
    }

    /// <summary>Tudo sai do mesmo usuário e do mesmo cartão, e a parcelada tem parcelas nascidas pagas e pendentes.</summary>
    private sealed class FaturaCobertaAutoDataAttribute : DomainAutoDataAttribute
    {
        public FaturaCobertaAutoDataAttribute()
            : base(fixture =>
            {
                fixture.Freeze<IdUsuario>();
                fixture.Freeze<Cartao>();
                fixture.Register(() => (Parcela)(NumeroPrimeiraParcelaPendente, 10));
            })
        {
        }
    }
}
