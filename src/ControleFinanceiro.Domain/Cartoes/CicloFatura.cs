using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Cartoes;

/// <summary>
/// O ciclo da fatura do cartão: o dia de vencimento e o dia de fechamento, que sempre andam juntos. Os cartões do mesmo
/// banco com o mesmo ciclo saem na mesma fatura.
/// </summary>
public sealed class CicloFatura : ValueObject
{
    public DiaVencimentoCartao DiaVencimento { get; }
    public DiaFechamentoCartao DiaFechamento { get; }

    private CicloFatura(DiaVencimentoCartao diaVencimento, DiaFechamentoCartao diaFechamento)
    {
        DiaVencimento = diaVencimento;
        DiaFechamento = diaFechamento;
    }

    /// <remarks>Não falha: cada dia já garante o próprio intervalo, e qualquer par deles é um ciclo.</remarks>
    public static CicloFatura Criar(DiaVencimentoCartao diaVencimento, DiaFechamentoCartao diaFechamento) =>
        new(diaVencimento, diaFechamento);

    /// <summary>O vencimento da fatura no mês, no dia de vencimento do ciclo.</summary>
    public VencimentoFatura VencimentoNoMes(MesReferencia mesVencimento) => VencimentoFatura.Projetado(mesVencimento, DiaVencimento);

    /// <summary>
    /// A data, no dia informado, da compra que cai na fatura que vence em <paramref name="mesVencimento"/>: o dia de
    /// fechamento é o último dia de compras da fatura, e o vencimento cai no mês do fechamento só quando o dia de
    /// vencimento é maior que o de fechamento; com os dois dias iguais, vai para o mês seguinte. Pode ficar até dois meses
    /// antes dele. Serve à previsão do que ainda não foi importado: a compra importada é da fatura que a trouxe.
    /// </summary>
    /// <remarks>
    /// O banco empurra o fechamento que cai em fim de semana ou feriado, e o cálculo não sabe disso: a compra prevista
    /// para esses dias pode sair na fatura vizinha.
    /// </remarks>
    public DateOnly DataOcorrenciaQueVenceEm(MesReferencia mesVencimento, DiaValidoEmTodoMes dia)
    {
        MesReferencia mesFechamento = VenceNoMesDoFechamento ? mesVencimento : mesVencimento.Anterior();
        MesReferencia mesCompra = dia <= DiaFechamento ? mesFechamento : mesFechamento.Anterior();

        return mesCompra.NoDia(dia);
    }

    private bool VenceNoMesDoFechamento => DiaVencimento > DiaFechamento;

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return DiaVencimento;
        yield return DiaFechamento;
    }
}
