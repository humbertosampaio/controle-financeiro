namespace ControleFinanceiro.Domain.Cartoes;

/// <summary>
/// O último dia de compras da fatura do cartão, de 1 a 31: há banco que fecha depois do dia 28. Nunca vira data, só se
/// compara com o dia da compra, e o dia que o mês não tem se lê como "até o fim do mês".
/// </summary>
public sealed class DiaFechamentoCartao : SimpleValueObject<int>
{
    public const int Minimo = 1;
    public const int Maximo = 31;

    private DiaFechamentoCartao(int value) : base(value)
    {
    }

    public static Result<DiaFechamentoCartao> Criar(int dia)
    {
        return Result.SuccessIf(
            dia is >= Minimo and <= Maximo,
            value: new DiaFechamentoCartao(dia),
            $"O dia de fechamento do cartão deve estar entre {Minimo} e {Maximo}. Valor fornecido: {dia}");
    }

    public static explicit operator DiaFechamentoCartao(int dia) => Criar(dia).Value;
}
