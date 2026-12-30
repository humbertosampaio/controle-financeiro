namespace ControleFinanceiro.Domain.Shared.ValueObjects;

/// <summary>
/// Representa um valor monetário em Reais (BRL) maior que zero, já arredondado para centavos. Onde o zero também vale, use
/// o <see cref="ReaisNaoNegativo"/>, em que todo positivo se converte. Para comparar com um deles, converta antes: a
/// igualdade confere também o tipo, e os dois com o mesmo valor saem diferentes.
/// </summary>
public sealed class ReaisPositivo : Reais
{
    private ReaisPositivo(decimal valor) : base(valor)
    {
    }

    public static Result<ReaisPositivo> Criar(Reais reais) => Criar(reais.Value);

    public static Result<ReaisPositivo> Criar(decimal valor)
    {
        return Result.Success(Arredondar(valor))
            .Ensure(
                v => v > 0,
                v =>
                {
                    FormattableString erro = $"O valor deve ser maior que zero. Encontrado: {v}";
                    return erro.ToString(FormatProvider);
                })
            .Map(v => new ReaisPositivo(v));
    }

    public static explicit operator ReaisPositivo(decimal valor) => Criar(valor).Value;

    public static implicit operator ReaisNaoNegativo(ReaisPositivo reaisPositivo) => (ReaisNaoNegativo)reaisPositivo.Value;
}
