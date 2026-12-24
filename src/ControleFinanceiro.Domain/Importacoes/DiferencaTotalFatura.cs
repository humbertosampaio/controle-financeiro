using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Importacoes;

/// <summary>
/// Quanto o total gravado de uma fatura importada difere do total que o banco cobrou nela: a falta, quando os lançamentos
/// gravados somam menos que o cobrado, ou a sobra, quando somam mais. Diz o tamanho e o sentido da diferença, e não a
/// causa dela.
/// </summary>
/// <remarks>
/// Não sobrescreve o <see cref="object.ToString"/>: o valor não pode chegar ao log por uma interpolação. Quem escreve no
/// log usa o <see cref="AvisoSemValor"/>.
/// </remarks>
public sealed class DiferencaTotalFatura : ValueObject
{
    /// <summary>O vencimento da fatura que não fecha.</summary>
    public VencimentoFatura Vencimento { get; }

    /// <summary>O total que o banco cobrou, com sinal (<see cref="FaturaOpenFinance.TotalCobrado"/>).</summary>
    public Reais TotalCobrado { get; }

    /// <summary>O total cobrado menos o gravado, nunca zero: positivo na falta e negativo na sobra.</summary>
    public Reais Valor { get; }

    /// <summary>Interno porque só o <see cref="FaturaOpenFinance.ConferirTotalCom"/> garante que o valor não é zero.</summary>
    internal DiferencaTotalFatura(VencimentoFatura vencimento, Reais totalCobrado, Reais valor)
    {
        Vencimento = vencimento;
        TotalCobrado = totalCobrado;
        Valor = valor;
    }

    /// <summary>Se os lançamentos gravados somam menos que o cobrado. Falso na sobra, quando somam mais.</summary>
    public bool EhFalta => Valor > 0;

    /// <summary>O tamanho da diferença, sem o sentido, que é do <see cref="EhFalta"/>.</summary>
    public ReaisPositivo ValorAbsoluto => (ReaisPositivo)decimal.Abs(Valor);

    /// <summary>O aviso para o usuário e para o modelo, com o total cobrado e a diferença.</summary>
    public string Aviso =>
        $"A fatura que vence em {DataVencimento} não fecha com o total de {TotalCobrado} cobrado pelo banco: "
            + $"{(EhFalta ? "faltam" : "sobram")} {ValorAbsoluto} nos lançamentos gravados.";

    /// <summary>O aviso para o log, só com o vencimento e o sentido da diferença, sem nenhum valor.</summary>
    public string AvisoSemValor =>
        $"A fatura que vence em {DataVencimento} não fecha com o total cobrado pelo banco: "
            + $"os lançamentos gravados somam {(EhFalta ? "menos" : "mais")} que ele.";

    private string DataVencimento => Vencimento.Value.ToStringPtBr();

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Vencimento;
        yield return TotalCobrado;
        yield return Valor;
    }
}
