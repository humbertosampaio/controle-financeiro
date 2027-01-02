using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;
using System.Globalization;

namespace ControleFinanceiro.Domain.Tests.Importacoes;

public sealed class ExtratoTests
{
    [Theory]
    [InlineDomainAutoData(0, 5)]
    [InlineDomainAutoData(5, 0)]
    [InlineDomainAutoData(0, 0)]
    public void Criar_Quando_LancamentoNasPontasPeriodo_Deve_RetornarSucesso(
        int diasInicioAteLancamento,
        int diasLancamentoAteFim,
        Extrato extrato,
        LancamentoConta lancamento)
    {
        Periodo periodo = Periodo.Criar(lancamento.Data.AddDays(-diasInicioAteLancamento), lancamento.Data.AddDays(diasLancamentoAteFim)).Value;

        Result<Extrato> result = Criar(extrato, periodo, [lancamento]);

        result.Should().Succeed();
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_SemLancamentos_Deve_RetornarSucesso(Extrato extrato)
    {
        Result<Extrato> result = Criar(extrato, extrato.Periodo, lancamentos: []);

        result.Should().Succeed();
    }

    [Theory]
    [InlineDomainAutoData(1)]
    [InlineDomainAutoData(-1)]
    public void Criar_Quando_LancamentoForaPeriodo_Deve_RetornarFalhaComAData(
        int diasLancamentoAtePeriodo,
        Extrato extrato,
        LancamentoConta lancamento)
    {
        DateOnly diaPeriodo = lancamento.Data.AddDays(diasLancamentoAtePeriodo);

        Result<Extrato> result = Criar(extrato, Periodo.Criar(diaPeriodo, diaPeriodo).Value, [lancamento]);

        result.Should().FailWith($"O extrato traz lançamentos fora do período nestes dias: {Formatar(lancamento.Data)}.");
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_VariosLancamentosForaPeriodo_Deve_RetornarFalhaComTodasAsDatasSemRepetir(
        Extrato extrato,
        DateOnly dia,
        LancamentoConta lancamento)
    {
        DateOnly diaAnterior = dia.AddDays(-1);
        DateOnly diaSeguinte = dia.AddDays(1);

        Result<Extrato> result = Criar(
            extrato,
            Periodo.Criar(dia, dia).Value,
            [NaData(lancamento, diaSeguinte), NaData(lancamento, dia), NaData(lancamento, diaAnterior), NaData(lancamento, diaSeguinte)]);

        result.Should().FailWith($"O extrato traz lançamentos fora do período nestes dias: {Formatar(diaAnterior)}, {Formatar(diaSeguinte)}.");
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_MesmosCampos_Deve_SerIgual(Extrato extrato)
    {
        Extrato outro = Criar(extrato, extrato.Periodo, extrato.Lancamentos).Value;

        outro.Should().Be(extrato);
    }

    private static Result<Extrato> Criar(Extrato extrato, Periodo periodo, IEnumerable<LancamentoConta> lancamentos)
    {
        return Extrato.Criar(extrato.Banco, extrato.TipoConta, extrato.SufixoConta, periodo, lancamentos);
    }

    private static LancamentoConta NaData(LancamentoConta lancamento, DateOnly data)
    {
        return LancamentoConta.Criar(
            data,
            lancamento.Hora,
            lancamento.Valor,
            lancamento.Descricao,
            lancamento.Contraparte,
            lancamento.CategoriaBanco,
            lancamento.OperacaoInvestimento,
            lancamento.Identidade);
    }

    private static string Formatar(DateOnly data) => data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
}
