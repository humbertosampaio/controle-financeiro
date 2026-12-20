namespace ControleFinanceiro.Domain.Cartoes;

/// <summary>
/// O dia de vencimento da fatura do cartão, de 1 a 31: há cartão que vence depois do dia 28. No mês que não tem o dia,
/// a fatura vence no último dia dele (<see cref="VencimentoFatura.Projetado"/>).
/// </summary>
/// <remarks>
/// O banco empurra o vencimento que cai em fim de semana ou feriado, e o do fim do mês pode ir para o mês seguinte: como
/// o mês da fatura sai da data do vencimento, essa fatura colide com a do mês seguinte. Risco aceito na #302.
/// </remarks>
public sealed class DiaVencimentoCartao : SimpleValueObject<int>
{
    public const int Minimo = 1;
    public const int Maximo = 31;

    private DiaVencimentoCartao(int value) : base(value)
    {
    }

    public static Result<DiaVencimentoCartao> Criar(int dia)
    {
        return Result.SuccessIf(
            dia is >= Minimo and <= Maximo,
            value: new DiaVencimentoCartao(dia),
            $"O dia de vencimento do cartão deve estar entre {Minimo} e {Maximo}. Valor fornecido: {dia}");
    }

    public static explicit operator DiaVencimentoCartao(int dia) => Criar(dia).Value;
}
