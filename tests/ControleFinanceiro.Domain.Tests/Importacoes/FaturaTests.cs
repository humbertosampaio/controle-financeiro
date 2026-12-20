using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Importacoes;

public sealed class FaturaTests
{
    [Theory, DomainAutoData]
    public void Criar_Quando_SemLancamentosNemPagamentoAnterior_Deve_RetornarFalha(Fatura modelo)
    {
        Result<Fatura> result = Fatura.Criar(modelo.Banco, modelo.Vencimento, fechamento: null, lancamentos: [], pagamentosAnteriores: []);

        result.Should().FailWith("A fatura não traz lançamentos nem o pagamento da fatura anterior.");
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_SoPagamentoAnterior_Deve_TerSucessoSemFinais(Fatura modelo, PagamentoFaturaAnterior pagamento)
    {
        Result<Fatura> result = Fatura.Criar(modelo.Banco, modelo.Vencimento, fechamento: null, lancamentos: [], [pagamento]);

        Fatura fatura = result.Should().Succeed().Subject;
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
        Result<Fatura> result = Fatura.Criar(banco, vencimento, fechamento: null, [primeiro, segundo], [pagamento]);

        Fatura fatura = result.Should().Succeed().Subject;
        fatura.Banco.Should().Be(banco);
        fatura.Vencimento.Should().Be(vencimento);
        fatura.Lancamentos.Should().Equal(primeiro, segundo);
        fatura.PagamentosAnteriores.Should().Equal(pagamento);
    }

    [Theory, DomainAutoData]
    public void Sufixos_Deve_TrazerOsFinaisDistintosDosLancamentosNaOrdemDaPrimeiraAparicao(
        Fatura modelo,
        LancamentoCartao lancamento,
        SufixoCartao fisico,
        SufixoCartao virtualCartao,
        PagamentoFaturaAnterior pagamentoOutroFinal)
    {
        Fatura sut = Fatura.Criar(
            modelo.Banco,
            modelo.Vencimento,
            fechamento: null,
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
        Fatura modelo,
        LancamentoCartao primeiro,
        LancamentoCartao doOutroCartao,
        LancamentoCartao segundo,
        SufixoCartao sufixo,
        SufixoCartao outroSufixo)
    {
        Fatura sut = Fatura.Criar(
            modelo.Banco,
            modelo.Vencimento,
            fechamento: null,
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
        Fatura modelo,
        LancamentoCartao lancamento,
        DateOnly dia,
        SufixoCartao sufixo,
        SufixoCartao outroSufixo)
    {
        Fatura sut = Fatura.Criar(
            modelo.Banco,
            modelo.Vencimento,
            fechamento: null,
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
        Fatura modelo,
        LancamentoCartao lancamento,
        DateOnly dia,
        SufixoCartao sufixo,
        SufixoCartao outroSufixo)
    {
        Fatura sut = Fatura.Criar(
            modelo.Banco,
            modelo.Vencimento,
            fechamento: null,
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
        Fatura modelo,
        LancamentoCartao lancamento,
        PagamentoFaturaAnterior pagamento,
        DateOnly dia,
        SufixoCartao sufixo)
    {
        Fatura sut = Fatura.Criar(
            modelo.Banco,
            modelo.Vencimento,
            fechamento: null,
            [LancamentoFatura.Criar(NaData(lancamento, dia), sufixo)],
            [NaData(pagamento, dia.AddDays(-20))]).Value;

        sut.Periodo.Should().Be(Periodo.Criar(dia.AddDays(-20), dia).Value);
    }

    [Theory, DomainAutoData]
    public void PeriodoPagamentosAnteriores_Quando_Pagamentos_Deve_IrDaMenorAMaiorDataDosPagamentos(
        Fatura modelo,
        PagamentoFaturaAnterior pagamento,
        DateOnly dia)
    {
        Fatura sut = Fatura.Criar(
            modelo.Banco,
            modelo.Vencimento,
            fechamento: null,
            modelo.Lancamentos,
            [NaData(pagamento, dia), NaData(pagamento, dia.AddDays(-3))]).Value;

        sut.PeriodoPagamentosAnteriores.Should().HaveValue(Periodo.Criar(dia.AddDays(-3), dia).Value);
    }

    [Theory, DomainAutoData]
    public void PeriodoPagamentosAnteriores_Quando_SemPagamento_Deve_SerVazio(Fatura sut)
    {
        sut.PeriodoPagamentosAnteriores.Should().HaveNoValue();
    }

    [Theory, DomainAutoData]
    public void PeriodoImportacao_Quando_GuardaPagamentoAnterior_Deve_UnirComprasEPagamentos(
        Fatura modelo,
        LancamentoCartao lancamento,
        PagamentoFaturaAnterior pagamento,
        DateOnly dia,
        SufixoCartao sufixo)
    {
        Fatura sut = FaturaComPagamentoDepoisDasCompras(modelo, lancamento, pagamento, dia, sufixo);

        Maybe<Periodo> result = sut.PeriodoImportacao(sufixo, guardaPagamentoAnterior: true);

        result.Should().HaveValue(Periodo.Criar(dia.AddDays(-10), dia.AddDays(5)).Value);
    }

    [Theory, DomainAutoData]
    public void PeriodoImportacao_Quando_NaoGuardaPagamentoAnterior_Deve_SerOPeriodoDasCompras(
        Fatura modelo,
        LancamentoCartao lancamento,
        PagamentoFaturaAnterior pagamento,
        DateOnly dia,
        SufixoCartao sufixo)
    {
        Fatura sut = FaturaComPagamentoDepoisDasCompras(modelo, lancamento, pagamento, dia, sufixo);

        Maybe<Periodo> result = sut.PeriodoImportacao(sufixo, guardaPagamentoAnterior: false);

        result.Should().HaveValue(Periodo.Criar(dia.AddDays(-10), dia).Value);
    }

    [Theory, DomainAutoData]
    public void PeriodoImportacao_Quando_FinalSemCompraGuardaPagamentoAnterior_Deve_SerOPeriodoDosPagamentos(
        Fatura modelo,
        LancamentoCartao lancamento,
        PagamentoFaturaAnterior pagamento,
        DateOnly dia,
        SufixoCartao sufixo,
        SufixoCartao finalSemCompra)
    {
        Fatura sut = FaturaComPagamentoDepoisDasCompras(modelo, lancamento, pagamento, dia, sufixo);

        Maybe<Periodo> result = sut.PeriodoImportacao(finalSemCompra, guardaPagamentoAnterior: true);

        result.Should().HaveValue(Periodo.Criar(dia.AddDays(5), dia.AddDays(5)).Value);
    }

    [Theory, DomainAutoData]
    public void PeriodoImportacao_Quando_FinalSemCompraNaoGuardaPagamentoAnterior_Deve_SerVazio(
        Fatura modelo,
        LancamentoCartao lancamento,
        PagamentoFaturaAnterior pagamento,
        DateOnly dia,
        SufixoCartao sufixo,
        SufixoCartao finalSemCompra)
    {
        Fatura sut = FaturaComPagamentoDepoisDasCompras(modelo, lancamento, pagamento, dia, sufixo);

        Maybe<Periodo> result = sut.PeriodoImportacao(finalSemCompra, guardaPagamentoAnterior: false);

        result.Should().HaveNoValue();
    }

    [Theory, DomainAutoData]
    public void LancamentosCartao_Quando_FinalForaDaFatura_Deve_LancarExcecao(Fatura sut, SufixoCartao foraDaFatura)
    {
        Func<IReadOnlyList<LancamentoCartao>> act = () => sut.LancamentosCartao(foraDaFatura);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("sufixo");
    }

    [Theory, DomainAutoData]
    public void PeriodoCartao_Quando_FinalSemCompraNaFatura_Deve_SerVazio(Fatura sut, SufixoCartao foraDaFatura)
    {
        sut.PeriodoCartao(foraDaFatura).Should().HaveNoValue();
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_MesmosCampos_Deve_SerIgual(Fatura fatura)
    {
        Fatura outra = Fatura.Criar(fatura.Banco, fatura.Vencimento, fatura.Fechamento, fatura.Lancamentos, fatura.PagamentosAnteriores).Value;

        outra.Should().Be(fatura);
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_OutroBanco_Deve_SerDiferente(Fatura fatura)
    {
        Banco outroBanco = Banco.List.First(banco => banco != fatura.Banco);

        Fatura outra = Fatura.Criar(outroBanco, fatura.Vencimento, fatura.Fechamento, fatura.Lancamentos, fatura.PagamentosAnteriores).Value;

        outra.Should().NotBe(fatura);
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_OutroVencimento_Deve_SerDiferente(Fatura fatura)
    {
        Fatura outra = Fatura.Criar(fatura.Banco, (VencimentoFatura)fatura.Vencimento.Value.AddDays(1), fatura.Fechamento, fatura.Lancamentos, fatura.PagamentosAnteriores).Value;

        outra.Should().NotBe(fatura);
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_OutroFechamento_Deve_SerDiferente(Fatura fatura)
    {
        Fatura outra = Fatura.Criar(fatura.Banco, fatura.Vencimento, fechamento: null, fatura.Lancamentos, fatura.PagamentosAnteriores).Value;

        outra.Should().NotBe(fatura);
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_LancamentoAMais_Deve_SerDiferente(Fatura fatura, LancamentoFatura aMais)
    {
        Fatura outra = Fatura.Criar(fatura.Banco, fatura.Vencimento, fatura.Fechamento, fatura.Lancamentos.Append(aMais), fatura.PagamentosAnteriores).Value;

        outra.Should().NotBe(fatura);
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_PagamentoAnteriorAMais_Deve_SerDiferente(Fatura fatura, PagamentoFaturaAnterior aMais)
    {
        Fatura outra = Fatura.Criar(fatura.Banco, fatura.Vencimento, fatura.Fechamento, fatura.Lancamentos, fatura.PagamentosAnteriores.Append(aMais)).Value;

        outra.Should().NotBe(fatura);
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_LancamentosEmOutraOrdem_Deve_SerDiferente(
        Fatura modelo,
        LancamentoFatura primeiro,
        LancamentoFatura segundo)
    {
        Fatura fatura = Fatura.Criar(modelo.Banco, modelo.Vencimento, fechamento: null, [primeiro, segundo], pagamentosAnteriores: []).Value;

        Fatura outra = Fatura.Criar(modelo.Banco, modelo.Vencimento, fechamento: null, [segundo, primeiro], pagamentosAnteriores: []).Value;

        outra.Should().NotBe(fatura);
    }

    [Theory, DomainAutoData]
    public void ConferirPagamentoAnterior_Quando_HaPagamentoAnterior_Deve_TerSucesso(
        Fatura modelo,
        PagamentoFaturaAnterior pagamento)
    {
        Fatura fatura = Fatura.Criar(modelo.Banco, modelo.Vencimento, fechamento: null, modelo.Lancamentos, [pagamento]).Value;

        Result result = fatura.ConferirPagamentoAnterior();

        result.Should().Succeed();
    }

    [Theory, DomainAutoData]
    public void ConferirPagamentoAnterior_Quando_NenhumPagamentoAnterior_Deve_Falhar(Fatura fatura)
    {
        Result result = fatura.ConferirPagamentoAnterior();

        result.Should().FailWith("A fatura não traz o pagamento da fatura anterior: se não é a primeira fatura do cartão, confira se a fonte mudou a forma do lançamento.");
    }

    [Theory, DomainAutoData]
    public void ConferirVencimento_Quando_ComprasAntesDoVencimento_Deve_TerSucesso(Fatura modelo, LancamentoCartao lancamento)
    {
        Fatura fatura = ComLancamentos(
            modelo,
            lancamento.NaFatura(modelo.Vencimento.Value.AddDays(-1), parcela: null).ComoSaida(),
            lancamento.NaFatura(modelo.Vencimento.Value.AddMonths(-2), parcela: null).ComoSaida(),
            lancamento.NaFatura(modelo.Vencimento.Value.AddMonths(-9), (Parcela)(9, 10)).ComoSaida());

        UnitResult<Erro> result = fatura.ConferirVencimento();

        result.Should().Succeed();
    }

    [Theory, DomainAutoData]
    public void ConferirVencimento_Quando_CompraAVistaNoDiaDoVencimento_Deve_Falhar(Fatura modelo, LancamentoCartao lancamento)
    {
        Fatura fatura = ComLancamentos(modelo, lancamento.NaFatura(modelo.Vencimento, parcela: null).ComoSaida());

        UnitResult<Erro> result = fatura.ConferirVencimento();

        result.Should().FailWith(ErroVencimentoIncompativelComFatura.Instancia);
    }

    [Theory]
    [InlineDomainAutoData(0)]
    [InlineDomainAutoData(2)]
    public void ConferirVencimento_Quando_ParcelaAteDoisMesesDepoisDoMesDela_Deve_TerSucesso(
        int mesesDepoisPrimeiroMesPossivel,
        Fatura modelo,
        LancamentoCartao lancamento)
    {
        Parcela parcela = (Parcela)(3, 10);
        DateOnly noPrimeiroMesPossivel = modelo.Vencimento.Value.AddMonths(-mesesDepoisPrimeiroMesPossivel);
        DateOnly dataCompra = noPrimeiroMesPossivel.AddMonths(-parcela.QuantidadeParcelasAnteriores);
        Fatura fatura = ComLancamentos(modelo, lancamento.NaFatura(dataCompra, parcela).ComoSaida());

        UnitResult<Erro> result = fatura.ConferirVencimento();

        result.Should().Succeed();
    }

    [Theory]
    [InlineDomainAutoData(-1)]
    [InlineDomainAutoData(3)]
    public void ConferirVencimento_Quando_ParcelaAntesDoMesDelaOuMaisDeDoisMesesDepois_Deve_Falhar(
        int mesesDepoisPrimeiroMesPossivel,
        Fatura modelo,
        LancamentoCartao lancamento)
    {
        Parcela parcela = (Parcela)(3, 10);
        DateOnly noPrimeiroMesPossivel = modelo.Vencimento.Value.AddMonths(-mesesDepoisPrimeiroMesPossivel);
        DateOnly dataCompra = noPrimeiroMesPossivel.AddMonths(-parcela.QuantidadeParcelasAnteriores);
        Fatura fatura = ComLancamentos(modelo, lancamento.NaFatura(dataCompra, parcela).ComoSaida());

        UnitResult<Erro> result = fatura.ConferirVencimento();

        result.Should().FailWith(ErroVencimentoIncompativelComFatura.Instancia);
    }

    [Theory, DomainAutoData]
    public void ConferirVencimento_Quando_CompraAVistaMaisDeDoisMesesAntes_Deve_Falhar(Fatura modelo, LancamentoCartao lancamento)
    {
        Fatura fatura = ComLancamentos(modelo, lancamento.NaFatura(modelo.Vencimento.Value.AddMonths(-3), parcela: null).ComoSaida());

        UnitResult<Erro> result = fatura.ConferirVencimento();

        result.Should().FailWith(ErroVencimentoIncompativelComFatura.Instancia);
    }

    [Theory, DomainAutoData]
    public void ConferirVencimento_Quando_EstornoDepoisDoVencimento_Deve_TerSucesso(
        Fatura modelo,
        LancamentoCartao lancamento)
    {
        Fatura fatura = ComLancamentos(modelo, lancamento.NaFatura(modelo.Vencimento.Value.AddMonths(4), parcela: null).ComoEntrada());

        UnitResult<Erro> result = fatura.ConferirVencimento();

        result.Should().Succeed();
    }

    /// <summary>A fatura do mesmo banco e com o mesmo vencimento do modelo, só com estes lançamentos, num final dela.</summary>
    private static Fatura ComLancamentos(Fatura modelo, params LancamentoCartao[] lancamentos)
    {
        return Fatura
            .Criar(
                modelo.Banco,
                modelo.Vencimento,
                fechamento: null,
                lancamentos.Select(lancamento => LancamentoFatura.Criar(lancamento, modelo.Sufixos[0])),
                pagamentosAnteriores: [])
            .Value;
    }

    private static Fatura FaturaComPagamentoDepoisDasCompras(
        Fatura modelo,
        LancamentoCartao lancamento,
        PagamentoFaturaAnterior pagamento,
        DateOnly dia,
        SufixoCartao sufixo)
    {
        return Fatura.Criar(
            modelo.Banco,
            modelo.Vencimento,
            fechamento: null,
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
            lancamento.Contraparte,
            lancamento.Parcela,
            lancamento.CategoriaBanco,
            lancamento.Identidade);
    }
}
