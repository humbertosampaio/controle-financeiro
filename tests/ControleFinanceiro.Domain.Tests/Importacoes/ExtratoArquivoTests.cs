using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;
using System.Globalization;

namespace ControleFinanceiro.Domain.Tests.Importacoes;

public sealed class ExtratoArquivoTests
{
    [Theory, DomainAutoData]
    public void Criar_Quando_SaldosFecham_Deve_RetornarSucesso(
        ExtratoArquivo arquivo,
        DateOnly dia,
        Reais saldoBase,
        LancamentoConta primeiro,
        LancamentoConta segundo,
        LancamentoConta terceiro)
    {
        DateOnly diaSeguinte = dia.AddDays(3);

        Result<ExtratoArquivo> result = Criar(
            arquivo,
            Periodo.Criar(dia, diaSeguinte).Value,
            [LancamentoContabilizado.Criar(primeiro, dia), LancamentoContabilizado.Criar(segundo, diaSeguinte), LancamentoContabilizado.Criar(terceiro, diaSeguinte)],
            [SaldoDiario.Criar(dia, saldoBase), SaldoDiario.Criar(diaSeguinte, saldoBase + segundo.Valor + terceiro.Valor)]);

        result.Should().Succeed();
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_SaldoDeUmDiaNaoFecha_Deve_RetornarFalhaComAData(
        ExtratoArquivo arquivo,
        DateOnly dia,
        Reais saldoBase,
        LancamentoConta primeiro,
        LancamentoConta segundo)
    {
        DateOnly diaSeguinte = dia.AddDays(1);

        Result<ExtratoArquivo> result = Criar(
            arquivo,
            Periodo.Criar(dia, diaSeguinte).Value,
            [LancamentoContabilizado.Criar(primeiro, dia), LancamentoContabilizado.Criar(segundo, diaSeguinte)],
            [SaldoDiario.Criar(dia, saldoBase), SaldoDiario.Criar(diaSeguinte, saldoBase + segundo.Valor + 0.01m)]);

        result.Should().FailWith($"O saldo do dia {Formatar(diaSeguinte)} não fecha com os lançamentos do extrato.");
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_LancamentoComDataContabilNoDiaSeguinte_Deve_FecharOSaldoPelaDataContabil(
        ExtratoArquivo arquivo,
        DateOnly sabado,
        Reais saldoBase,
        LancamentoConta anterior,
        LancamentoConta pixSabado)
    {
        DateOnly sexta = sabado.AddDays(-1);
        DateOnly segunda = sabado.AddDays(2);
        LancamentoConta pix = LancamentoConta.Criar(
            sabado,
            pixSabado.Hora,
            pixSabado.Valor,
            pixSabado.Descricao,
            pixSabado.Contraparte,
            pixSabado.CategoriaBanco,
            pixSabado.Identidade);

        Result<ExtratoArquivo> result = Criar(
            arquivo,
            Periodo.Criar(sexta, segunda).Value,
            [LancamentoContabilizado.Criar(anterior, sexta), LancamentoContabilizado.Criar(pix, segunda)],
            [SaldoDiario.Criar(sexta, saldoBase), SaldoDiario.Criar(segunda, saldoBase + pix.Valor)]);

        result.Should().Succeed();
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_UmDiaContabilSo_Deve_RetornarSucesso(
        ExtratoArquivo arquivo,
        DateOnly dia,
        Reais saldo,
        LancamentoConta lancamento)
    {
        Result<ExtratoArquivo> result = Criar(
            arquivo,
            Periodo.Criar(dia, dia).Value,
            [LancamentoContabilizado.Criar(lancamento, dia)],
            [SaldoDiario.Criar(dia, saldo)]);

        result.Should().Succeed();
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_DiaContabilDepoisDoFimNaoFecha_Deve_IgnorarODia(
        ExtratoArquivo arquivo,
        DateOnly fim,
        Reais saldoBase,
        LancamentoConta noFim,
        LancamentoConta depoisDoFim)
    {
        DateOnly diaUtilSeguinte = fim.AddDays(2);

        Result<ExtratoArquivo> result = Criar(
            arquivo,
            Periodo.Criar(fim, fim).Value,
            [LancamentoContabilizado.Criar(noFim, fim), LancamentoContabilizado.Criar(depoisDoFim, diaUtilSeguinte)],
            [SaldoDiario.Criar(fim, saldoBase), SaldoDiario.Criar(diaUtilSeguinte, saldoBase + depoisDoFim.Valor + 0.01m)]);

        result.Should().Succeed();
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_DiaSemSaldo_Deve_RetornarFalhaComAData(
        ExtratoArquivo arquivo,
        DateOnly dia,
        Reais saldoBase,
        LancamentoConta primeiro,
        LancamentoConta segundo)
    {
        DateOnly diaSeguinte = dia.AddDays(1);

        Result<ExtratoArquivo> result = Criar(
            arquivo,
            Periodo.Criar(dia, diaSeguinte).Value,
            [LancamentoContabilizado.Criar(primeiro, dia), LancamentoContabilizado.Criar(segundo, diaSeguinte)],
            [SaldoDiario.Criar(dia, saldoBase)]);

        result.Should().FailWith($"O extrato não traz o saldo do dia {Formatar(diaSeguinte)}.");
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_PrimeiroDiaSemSaldo_Deve_RetornarFalhaComAData(
        ExtratoArquivo arquivo,
        DateOnly dia,
        Reais saldo,
        LancamentoConta primeiro,
        LancamentoConta segundo)
    {
        DateOnly diaSeguinte = dia.AddDays(1);

        Result<ExtratoArquivo> result = Criar(
            arquivo,
            Periodo.Criar(dia, diaSeguinte).Value,
            [LancamentoContabilizado.Criar(primeiro, dia), LancamentoContabilizado.Criar(segundo, diaSeguinte)],
            [SaldoDiario.Criar(diaSeguinte, saldo)]);

        result.Should().FailWith($"O extrato não traz o saldo do dia {Formatar(dia)}.");
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_DiasComMaisDeUmSaldo_Deve_RetornarFalhaComTodasAsDatas(
        ExtratoArquivo arquivo,
        DateOnly dia,
        Reais saldo,
        Reais outroSaldo,
        LancamentoConta lancamento)
    {
        DateOnly diaSemRepeticao = dia.AddDays(1);
        DateOnly outroDia = dia.AddDays(2);

        Result<ExtratoArquivo> result = Criar(
            arquivo,
            Periodo.Criar(dia, outroDia).Value,
            [LancamentoContabilizado.Criar(lancamento, dia)],
            [
                SaldoDiario.Criar(outroDia, saldo),
                SaldoDiario.Criar(dia, saldo),
                SaldoDiario.Criar(diaSemRepeticao, saldo),
                SaldoDiario.Criar(outroDia, outroSaldo),
                SaldoDiario.Criar(dia, outroSaldo),
            ]);

        result.Should().FailWith($"O extrato traz mais de um saldo nestes dias: {Formatar(dia)}, {Formatar(outroDia)}.");
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_MesmosCampos_Deve_SerIgual(ExtratoArquivo extrato)
    {
        ExtratoArquivo outro = ExtratoArquivo.Criar(
            extrato.Banco, extrato.TipoConta, extrato.SufixoConta, extrato.Periodo, extrato.LancamentosContabilizados, extrato.Saldos).Value;

        outro.Should().Be(extrato);
    }

    private static Result<ExtratoArquivo> Criar(
        ExtratoArquivo arquivo,
        Periodo periodo,
        IEnumerable<LancamentoContabilizado> lancamentos,
        IEnumerable<SaldoDiario> saldos)
    {
        return ExtratoArquivo.Criar(arquivo.Banco, arquivo.TipoConta, arquivo.SufixoConta, periodo, lancamentos, saldos);
    }

    private static string Formatar(DateOnly data) => data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
}
