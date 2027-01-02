using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Transacoes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Importacoes;

public sealed class FaturaOpenFinanceTests
{
    [Theory, DomainAutoData]
    public void Criar_Quando_SemLancamentosNemPagamentoAnterior_Deve_RetornarFalha(FaturaOpenFinance modelo)
    {
        Result<FaturaOpenFinance> result = FaturaOpenFinance.Criar(modelo.Banco, modelo.Vencimento, fechamento: null, totalCobrado: null, lancamentos: [], pagamentosAnteriores: []);

        result.Should().FailWith("A fatura não traz lançamentos nem o pagamento da fatura anterior.");
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_SoPagamentoAnterior_Deve_TerSucessoSemFinais(FaturaOpenFinance modelo, PagamentoFaturaAnterior pagamento)
    {
        Result<FaturaOpenFinance> result = FaturaOpenFinance.Criar(modelo.Banco, modelo.Vencimento, fechamento: null, totalCobrado: null, lancamentos: [], [pagamento]);

        FaturaOpenFinance fatura = result.Should().Succeed().Subject;
        fatura.PagamentosAnteriores.Should().Equal(pagamento);
        fatura.Sufixos.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void Criar_Deve_GuardarOBancoOVencimentoOsLancamentosNaOrdemDaFaturaEOPagamentoAnterior(
        Banco banco,
        VencimentoFatura vencimento,
        LancamentoFatura primeiro,
        LancamentoFatura segundo,
        PagamentoFaturaAnterior pagamento)
    {
        Result<FaturaOpenFinance> result = FaturaOpenFinance.Criar(banco, vencimento, fechamento: null, totalCobrado: null, [primeiro, segundo], [pagamento]);

        FaturaOpenFinance fatura = result.Should().Succeed().Subject;
        fatura.Banco.Should().Be(banco);
        fatura.Vencimento.Should().Be(vencimento);
        fatura.Lancamentos.Should().Equal(primeiro, segundo);
        fatura.PagamentosAnteriores.Should().Equal(pagamento);
    }

    [Theory, DomainAutoData]
    public void Sufixos_Deve_TrazerOsFinaisDistintosDosLancamentosNaOrdemDaPrimeiraAparicao(
        FaturaOpenFinance modelo,
        LancamentoCartao lancamento,
        SufixoCartao fisico,
        SufixoCartao virtualCartao,
        PagamentoFaturaAnterior pagamentoOutroFinal)
    {
        FaturaOpenFinance sut = FaturaOpenFinance.Criar(
            modelo.Banco,
            modelo.Vencimento,
            fechamento: null,
            totalCobrado: null,
            [
                LancamentoFatura.Criar(lancamento, virtualCartao),
                LancamentoFatura.Criar(lancamento, fisico),
                LancamentoFatura.Criar(lancamento, virtualCartao),
            ],
            [pagamentoOutroFinal]).Value;

        sut.Sufixos.Should().Equal(virtualCartao, fisico);
    }

    [Theory, DomainAutoData]
    public void LancamentosCartao_Deve_TrazerSoOsDoFinalNaOrdemDaFatura(
        FaturaOpenFinance modelo,
        LancamentoCartao primeiro,
        LancamentoCartao doOutroCartao,
        LancamentoCartao segundo,
        SufixoCartao sufixo,
        SufixoCartao outroSufixo)
    {
        FaturaOpenFinance sut = FaturaOpenFinance.Criar(
            modelo.Banco,
            modelo.Vencimento,
            fechamento: null,
            totalCobrado: null,
            [
                LancamentoFatura.Criar(primeiro, sufixo),
                LancamentoFatura.Criar(doOutroCartao, outroSufixo),
                LancamentoFatura.Criar(segundo, sufixo),
            ],
            pagamentosAnteriores: []).Value;

        sut.LancamentosCartao(sufixo).Should().Equal(primeiro, segundo);
    }

    [Theory, DomainAutoData]
    public void PeriodoCartao_Quando_DatasForaDeOrdem_Deve_IrDaMenorAMaiorDataDeCompraDoCartao(
        FaturaOpenFinance modelo,
        LancamentoCartao lancamento,
        DateOnly dia,
        SufixoCartao sufixo,
        SufixoCartao outroSufixo)
    {
        FaturaOpenFinance sut = FaturaOpenFinance.Criar(
            modelo.Banco,
            modelo.Vencimento,
            fechamento: null,
            totalCobrado: null,
            [
                LancamentoFatura.Criar(NaData(lancamento, dia), sufixo),
                LancamentoFatura.Criar(NaData(lancamento, dia.AddDays(-270)), sufixo),
                LancamentoFatura.Criar(NaData(lancamento, dia.AddDays(-400)), outroSufixo),
                LancamentoFatura.Criar(NaData(lancamento, dia.AddDays(-10)), sufixo),
                LancamentoFatura.Criar(NaData(lancamento, dia.AddDays(5)), outroSufixo),
            ],
            pagamentosAnteriores: []).Value;

        sut.PeriodoCartao(sufixo).Should().HaveValue(Periodo.Criar(dia.AddDays(-270), dia).Value);
    }

    [Theory, DomainAutoData]
    public void Periodo_Quando_VariosCartoes_Deve_IrDaMenorAMaiorDataDeCompraDeTodos(
        FaturaOpenFinance modelo,
        LancamentoCartao lancamento,
        DateOnly dia,
        SufixoCartao sufixo,
        SufixoCartao outroSufixo)
    {
        FaturaOpenFinance sut = FaturaOpenFinance.Criar(
            modelo.Banco,
            modelo.Vencimento,
            fechamento: null,
            totalCobrado: null,
            [
                LancamentoFatura.Criar(NaData(lancamento, dia), sufixo),
                LancamentoFatura.Criar(NaData(lancamento, dia.AddDays(-400)), outroSufixo),
                LancamentoFatura.Criar(NaData(lancamento, dia.AddDays(-10)), sufixo),
                LancamentoFatura.Criar(NaData(lancamento, dia.AddDays(5)), outroSufixo),
            ],
            pagamentosAnteriores: []).Value;

        sut.Periodo.Should().Be(Periodo.Criar(dia.AddDays(-400), dia.AddDays(5)).Value);
    }

    [Theory, DomainAutoData]
    public void Periodo_Quando_PagamentoAnteriorForaDasCompras_Deve_IncluirAData(
        FaturaOpenFinance modelo,
        LancamentoCartao lancamento,
        PagamentoFaturaAnterior pagamento,
        DateOnly dia,
        SufixoCartao sufixo)
    {
        FaturaOpenFinance sut = FaturaOpenFinance.Criar(
            modelo.Banco,
            modelo.Vencimento,
            fechamento: null,
            totalCobrado: null,
            [LancamentoFatura.Criar(NaData(lancamento, dia), sufixo)],
            [NaData(pagamento, dia.AddDays(-20))]).Value;

        sut.Periodo.Should().Be(Periodo.Criar(dia.AddDays(-20), dia).Value);
    }

    [Theory, DomainAutoData]
    public void PeriodoPagamentosAnteriores_Quando_Pagamentos_Deve_IrDaMenorAMaiorDataDosPagamentos(
        FaturaOpenFinance modelo,
        PagamentoFaturaAnterior pagamento,
        DateOnly dia)
    {
        FaturaOpenFinance sut = FaturaOpenFinance.Criar(
            modelo.Banco,
            modelo.Vencimento,
            fechamento: null,
            totalCobrado: null,
            modelo.Lancamentos,
            [NaData(pagamento, dia), NaData(pagamento, dia.AddDays(-3))]).Value;

        sut.PeriodoPagamentosAnteriores.Should().HaveValue(Periodo.Criar(dia.AddDays(-3), dia).Value);
    }

    [Theory, DomainAutoData]
    public void PeriodoPagamentosAnteriores_Quando_SemPagamento_Deve_SerVazio(FaturaOpenFinance sut)
    {
        sut.PeriodoPagamentosAnteriores.Should().HaveNoValue();
    }

    [Theory, DomainAutoData]
    public void PeriodoImportacao_Quando_GuardaPagamentoAnterior_Deve_UnirComprasEPagamentos(
        FaturaOpenFinance modelo,
        LancamentoCartao lancamento,
        PagamentoFaturaAnterior pagamento,
        DateOnly dia,
        SufixoCartao sufixo)
    {
        FaturaOpenFinance sut = FaturaComPagamentoDepoisDasCompras(modelo, lancamento, pagamento, dia, sufixo);

        Maybe<Periodo> result = sut.PeriodoImportacao(sufixo, guardaPagamentoAnterior: true);

        result.Should().HaveValue(Periodo.Criar(dia.AddDays(-10), dia.AddDays(5)).Value);
    }

    [Theory, DomainAutoData]
    public void PeriodoImportacao_Quando_NaoGuardaPagamentoAnterior_Deve_SerOPeriodoDasCompras(
        FaturaOpenFinance modelo,
        LancamentoCartao lancamento,
        PagamentoFaturaAnterior pagamento,
        DateOnly dia,
        SufixoCartao sufixo)
    {
        FaturaOpenFinance sut = FaturaComPagamentoDepoisDasCompras(modelo, lancamento, pagamento, dia, sufixo);

        Maybe<Periodo> result = sut.PeriodoImportacao(sufixo, guardaPagamentoAnterior: false);

        result.Should().HaveValue(Periodo.Criar(dia.AddDays(-10), dia).Value);
    }

    [Theory, DomainAutoData]
    public void PeriodoImportacao_Quando_FinalSemCompraGuardaPagamentoAnterior_Deve_SerOPeriodoDosPagamentos(
        FaturaOpenFinance modelo,
        LancamentoCartao lancamento,
        PagamentoFaturaAnterior pagamento,
        DateOnly dia,
        SufixoCartao sufixo,
        SufixoCartao finalSemCompra)
    {
        FaturaOpenFinance sut = FaturaComPagamentoDepoisDasCompras(modelo, lancamento, pagamento, dia, sufixo);

        Maybe<Periodo> result = sut.PeriodoImportacao(finalSemCompra, guardaPagamentoAnterior: true);

        result.Should().HaveValue(Periodo.Criar(dia.AddDays(5), dia.AddDays(5)).Value);
    }

    [Theory, DomainAutoData]
    public void PeriodoImportacao_Quando_FinalSemCompraNaoGuardaPagamentoAnterior_Deve_SerVazio(
        FaturaOpenFinance modelo,
        LancamentoCartao lancamento,
        PagamentoFaturaAnterior pagamento,
        DateOnly dia,
        SufixoCartao sufixo,
        SufixoCartao finalSemCompra)
    {
        FaturaOpenFinance sut = FaturaComPagamentoDepoisDasCompras(modelo, lancamento, pagamento, dia, sufixo);

        Maybe<Periodo> result = sut.PeriodoImportacao(finalSemCompra, guardaPagamentoAnterior: false);

        result.Should().HaveNoValue();
    }

    [Theory, DomainAutoData]
    public void LancamentosCartao_Quando_FinalForaDaFatura_Deve_LancarExcecao(FaturaOpenFinance sut, SufixoCartao foraDaFatura)
    {
        Func<IReadOnlyList<LancamentoCartao>> act = () => sut.LancamentosCartao(foraDaFatura);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("sufixo");
    }

    [Theory, DomainAutoData]
    public void PeriodoCartao_Quando_FinalSemCompraNaFatura_Deve_SerVazio(FaturaOpenFinance sut, SufixoCartao foraDaFatura)
    {
        sut.PeriodoCartao(foraDaFatura).Should().HaveNoValue();
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_MesmosCampos_Deve_SerIgual(FaturaOpenFinance fatura)
    {
        FaturaOpenFinance outra = FaturaOpenFinance.Criar(fatura.Banco, fatura.Vencimento, fatura.Fechamento, fatura.TotalCobrado, fatura.Lancamentos, fatura.PagamentosAnteriores).Value;

        outra.Should().Be(fatura);
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_OutroBanco_Deve_SerDiferente(FaturaOpenFinance fatura)
    {
        Banco outroBanco = Banco.List.First(banco => banco != fatura.Banco);

        FaturaOpenFinance outra = FaturaOpenFinance.Criar(outroBanco, fatura.Vencimento, fatura.Fechamento, fatura.TotalCobrado, fatura.Lancamentos, fatura.PagamentosAnteriores).Value;

        outra.Should().NotBe(fatura);
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_OutroVencimento_Deve_SerDiferente(FaturaOpenFinance fatura)
    {
        FaturaOpenFinance outra = FaturaOpenFinance.Criar(fatura.Banco, (VencimentoFatura)fatura.Vencimento.Value.AddDays(1), fatura.Fechamento, fatura.TotalCobrado, fatura.Lancamentos, fatura.PagamentosAnteriores).Value;

        outra.Should().NotBe(fatura);
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_OutroFechamento_Deve_SerDiferente(FaturaOpenFinance fatura)
    {
        FaturaOpenFinance outra = FaturaOpenFinance.Criar(fatura.Banco, fatura.Vencimento, fechamento: null, fatura.TotalCobrado, fatura.Lancamentos, fatura.PagamentosAnteriores).Value;

        outra.Should().NotBe(fatura);
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_OutroTotal_Deve_SerDiferente(FaturaOpenFinance fatura, Reais outroTotal)
    {
        FaturaOpenFinance outra = FaturaOpenFinance.Criar(fatura.Banco, fatura.Vencimento, fatura.Fechamento, outroTotal, fatura.Lancamentos, fatura.PagamentosAnteriores).Value;

        outra.Should().NotBe(fatura);
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_LancamentoAMais_Deve_SerDiferente(FaturaOpenFinance fatura, LancamentoFatura aMais)
    {
        FaturaOpenFinance outra = FaturaOpenFinance.Criar(fatura.Banco, fatura.Vencimento, fatura.Fechamento, fatura.TotalCobrado, fatura.Lancamentos.Append(aMais), fatura.PagamentosAnteriores).Value;

        outra.Should().NotBe(fatura);
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_PagamentoAnteriorAMais_Deve_SerDiferente(FaturaOpenFinance fatura, PagamentoFaturaAnterior aMais)
    {
        FaturaOpenFinance outra = FaturaOpenFinance.Criar(fatura.Banco, fatura.Vencimento, fatura.Fechamento, fatura.TotalCobrado, fatura.Lancamentos, fatura.PagamentosAnteriores.Append(aMais)).Value;

        outra.Should().NotBe(fatura);
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_LancamentosEmOutraOrdem_Deve_SerDiferente(
        FaturaOpenFinance modelo,
        LancamentoFatura primeiro,
        LancamentoFatura segundo)
    {
        FaturaOpenFinance fatura = FaturaOpenFinance.Criar(modelo.Banco, modelo.Vencimento, fechamento: null, totalCobrado: null, [primeiro, segundo], pagamentosAnteriores: []).Value;

        FaturaOpenFinance outra = FaturaOpenFinance.Criar(modelo.Banco, modelo.Vencimento, fechamento: null, totalCobrado: null, [segundo, primeiro], pagamentosAnteriores: []).Value;

        outra.Should().NotBe(fatura);
    }

    [Theory, DomainAutoData]
    public void ConferirPagamentoAnterior_Quando_HaPagamentoAnterior_Deve_TerSucesso(
        FaturaOpenFinance modelo,
        PagamentoFaturaAnterior pagamento)
    {
        FaturaOpenFinance fatura = FaturaOpenFinance.Criar(modelo.Banco, modelo.Vencimento, fechamento: null, totalCobrado: null, modelo.Lancamentos, [pagamento]).Value;

        Result result = fatura.ConferirPagamentoAnterior();

        result.Should().Succeed();
    }

    [Theory, DomainAutoData]
    public void ConferirPagamentoAnterior_Quando_NenhumPagamentoAnterior_Deve_Falhar(FaturaOpenFinance fatura)
    {
        Result result = fatura.ConferirPagamentoAnterior();

        result.Should().FailWith("A fatura não traz o pagamento da fatura anterior: se não é a primeira fatura do cartão, confira se a fonte mudou a forma do lançamento.");
    }

    // Os três sinais do total: a fatura que cobra, a zerada e a que deixa crédito.
    [Theory]
    [InlineDomainAutoData(150)]
    [InlineDomainAutoData(0)]
    [InlineDomainAutoData(-20)]
    public void ConferirTotalCom_Quando_GravadoIgualAoCobrado_Deve_TerSucesso(int total, FaturaOpenFinance modelo)
    {
        FaturaOpenFinance fatura = ComTotal(modelo, total);

        UnitResult<DiferencaTotalFatura> result = fatura.ConferirTotalCom(total);

        result.Should().Succeed();
    }

    [Theory, DomainAutoData]
    public void ConferirTotalCom_Quando_FaturaSemTotal_Deve_TerSucesso(FaturaOpenFinance modelo, Reais totalGravado)
    {
        FaturaOpenFinance fatura = ComTotal(modelo, total: null);

        UnitResult<DiferencaTotalFatura> result = fatura.ConferirTotalCom(totalGravado);

        result.Should().Succeed();
    }

    [Theory, DomainAutoData]
    public void ConferirTotalCom_Quando_GravadoMenorQueOCobrado_Deve_FalharComAFalta(FaturaOpenFinance modelo)
    {
        FaturaOpenFinance fatura = ComTotal(modelo, total: 150m);

        UnitResult<DiferencaTotalFatura> result = fatura.ConferirTotalCom(130m);

        DiferencaTotalFatura diferenca = result.Should().Fail().Subject;
        diferenca.Vencimento.Should().Be(fatura.Vencimento);
        diferenca.TotalCobrado.Should().Be((Reais)150m);
        diferenca.Valor.Should().Be((Reais)20m);
    }

    [Theory, DomainAutoData]
    public void ConferirTotalCom_Quando_GravadoMaiorQueOCobrado_Deve_FalharComASobra(FaturaOpenFinance modelo)
    {
        FaturaOpenFinance fatura = ComTotal(modelo, total: 150m);

        UnitResult<DiferencaTotalFatura> result = fatura.ConferirTotalCom(170m);

        result.Should().Fail().Subject.Valor.Should().Be((Reais)(-20m));
    }

    [Theory, DomainAutoData]
    public void ConferirTotalCom_Quando_UmCentavoDeDiferenca_Deve_Falhar(FaturaOpenFinance modelo)
    {
        FaturaOpenFinance fatura = ComTotal(modelo, total: 150m);

        UnitResult<DiferencaTotalFatura> result = fatura.ConferirTotalCom(149.99m);

        result.Should().Fail().Subject.Valor.Should().Be((Reais)0.01m);
    }

    [Theory, DomainAutoData]
    public void ConferirVencimento_Quando_ComprasAntesDoVencimento_Deve_TerSucesso(FaturaOpenFinance modelo, LancamentoCartao lancamento)
    {
        FaturaOpenFinance fatura = ComLancamentos(
            modelo,
            lancamento.NaFatura(modelo.Vencimento.Value.AddDays(-1), parcela: null).ComoSaida(),
            lancamento.NaFatura(modelo.Vencimento.Value.AddMonths(-2), parcela: null).ComoSaida(),
            lancamento.NaFatura(modelo.Vencimento.Value.AddMonths(-9), (Parcela)(9, 10)).ComoSaida());

        UnitResult<Erro> result = fatura.ConferirVencimento();

        result.Should().Succeed();
    }

    [Theory, DomainAutoData]
    public void ConferirVencimento_Quando_CompraAVistaNoDiaDoVencimento_Deve_Falhar(FaturaOpenFinance modelo, LancamentoCartao lancamento)
    {
        FaturaOpenFinance fatura = ComLancamentos(modelo, lancamento.NaFatura(modelo.Vencimento, parcela: null).ComoSaida());

        UnitResult<Erro> result = fatura.ConferirVencimento();

        result.Should().FailWith(ErroVencimentoIncompativelComFatura.Instancia);
    }

    [Theory]
    [InlineDomainAutoData(0)]
    [InlineDomainAutoData(2)]
    public void ConferirVencimento_Quando_ParcelaAteDoisMesesDepoisDoMesDela_Deve_TerSucesso(
        int mesesDepoisPrimeiroMesPossivel,
        FaturaOpenFinance modelo,
        LancamentoCartao lancamento)
    {
        Parcela parcela = (Parcela)(3, 10);
        DateOnly noPrimeiroMesPossivel = modelo.Vencimento.Value.AddMonths(-mesesDepoisPrimeiroMesPossivel);
        DateOnly dataCompra = noPrimeiroMesPossivel.AddMonths(-parcela.QuantidadeParcelasAnteriores);
        FaturaOpenFinance fatura = ComLancamentos(modelo, lancamento.NaFatura(dataCompra, parcela).ComoSaida());

        UnitResult<Erro> result = fatura.ConferirVencimento();

        result.Should().Succeed();
    }

    [Theory]
    [InlineDomainAutoData(-1)]
    [InlineDomainAutoData(3)]
    public void ConferirVencimento_Quando_ParcelaAntesDoMesDelaOuMaisDeDoisMesesDepois_Deve_Falhar(
        int mesesDepoisPrimeiroMesPossivel,
        FaturaOpenFinance modelo,
        LancamentoCartao lancamento)
    {
        Parcela parcela = (Parcela)(3, 10);
        DateOnly noPrimeiroMesPossivel = modelo.Vencimento.Value.AddMonths(-mesesDepoisPrimeiroMesPossivel);
        DateOnly dataCompra = noPrimeiroMesPossivel.AddMonths(-parcela.QuantidadeParcelasAnteriores);
        FaturaOpenFinance fatura = ComLancamentos(modelo, lancamento.NaFatura(dataCompra, parcela).ComoSaida());

        UnitResult<Erro> result = fatura.ConferirVencimento();

        result.Should().FailWith(ErroVencimentoIncompativelComFatura.Instancia);
    }

    [Theory, DomainAutoData]
    public void ConferirVencimento_Quando_CompraAVistaMaisDeDoisMesesAntes_Deve_Falhar(FaturaOpenFinance modelo, LancamentoCartao lancamento)
    {
        FaturaOpenFinance fatura = ComLancamentos(modelo, lancamento.NaFatura(modelo.Vencimento.Value.AddMonths(-3), parcela: null).ComoSaida());

        UnitResult<Erro> result = fatura.ConferirVencimento();

        result.Should().FailWith(ErroVencimentoIncompativelComFatura.Instancia);
    }

    [Theory, DomainAutoData]
    public void ConferirVencimento_Quando_EstornoDepoisDoVencimento_Deve_TerSucesso(
        FaturaOpenFinance modelo,
        LancamentoCartao lancamento)
    {
        FaturaOpenFinance fatura = ComLancamentos(modelo, lancamento.NaFatura(modelo.Vencimento.Value.AddMonths(4), parcela: null).ComoEntrada());

        UnitResult<Erro> result = fatura.ConferirVencimento();

        result.Should().Succeed();
    }

    /// <summary>A fatura do modelo, com o total pedido.</summary>
    private static FaturaOpenFinance ComTotal(FaturaOpenFinance modelo, Reais? total) =>
        FaturaOpenFinance.Criar(modelo.Banco, modelo.Vencimento, modelo.Fechamento, total, modelo.Lancamentos, modelo.PagamentosAnteriores).Value;

    /// <summary>A fatura do mesmo banco e com o mesmo vencimento do modelo, só com estes lançamentos, num final dela.</summary>
    private static FaturaOpenFinance ComLancamentos(FaturaOpenFinance modelo, params LancamentoCartao[] lancamentos)
    {
        return FaturaOpenFinance
            .Criar(
                modelo.Banco,
                modelo.Vencimento,
                fechamento: null,
                totalCobrado: null,
                lancamentos.Select(lancamento => LancamentoFatura.Criar(lancamento, modelo.Sufixos[0])),
                pagamentosAnteriores: [])
            .Value;
    }

    private static FaturaOpenFinance FaturaComPagamentoDepoisDasCompras(
        FaturaOpenFinance modelo,
        LancamentoCartao lancamento,
        PagamentoFaturaAnterior pagamento,
        DateOnly dia,
        SufixoCartao sufixo)
    {
        return FaturaOpenFinance.Criar(
            modelo.Banco,
            modelo.Vencimento,
            fechamento: null,
            totalCobrado: null,
            [
                LancamentoFatura.Criar(NaData(lancamento, dia), sufixo),
                LancamentoFatura.Criar(NaData(lancamento, dia.AddDays(-10)), sufixo),
            ],
            [NaData(pagamento, dia.AddDays(5))]).Value;
    }

    private static PagamentoFaturaAnterior NaData(PagamentoFaturaAnterior pagamento, DateOnly data) =>
        PagamentoFaturaAnterior.Criar(data, pagamento.Valor, pagamento.Descricao, pagamento.Sufixo);

    private static LancamentoCartao NaData(LancamentoCartao lancamento, DateOnly data)
    {
        return LancamentoCartao.Criar(
            data,
            lancamento.Hora,
            lancamento.Valor,
            lancamento.Descricao,
            lancamento.Contraparte.Texto,
            lancamento.Parcela,
            lancamento.CategoriaBanco,
            lancamento.Identidade);
    }
}
