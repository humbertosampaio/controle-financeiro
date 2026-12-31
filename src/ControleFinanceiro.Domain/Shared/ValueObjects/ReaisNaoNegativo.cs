namespace ControleFinanceiro.Domain.Shared.ValueObjects;

/// <summary>
/// Representa um valor monetário em Reais (BRL) que não é negativo: maior ou igual a zero
/// </summary>
public sealed class ReaisNaoNegativo : Reais
{
    public static readonly ReaisNaoNegativo Zero = new(0m);

    private ReaisNaoNegativo(decimal valor) : base(valor)
    {
    }

    public static Result<ReaisNaoNegativo> Criar(Reais reais) => Criar(reais.Value);

    public static Result<ReaisNaoNegativo> Criar(decimal valor)
    {
        return Result.Success(Arredondar(valor))
            .Ensure(
                v => v >= 0,
                v =>
                {
                    FormattableString erro = $"O valor não pode ser negativo. Encontrado: {v}";
                    return erro.ToString(FormatProvider);
                })
            .Map(v => new ReaisNaoNegativo(v));
    }

    public static explicit operator ReaisNaoNegativo(decimal valor) => Criar(valor).Value;
}
