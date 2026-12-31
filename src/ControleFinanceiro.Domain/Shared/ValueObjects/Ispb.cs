namespace ControleFinanceiro.Domain.Shared.ValueObjects;

/// <summary>
/// O código de 8 dígitos que identifica uma instituição no Banco Central (Identificador do Sistema de Pagamentos
/// Brasileiro). É um identificador, não um número, e guarda os zeros à esquerda.
/// </summary>
public sealed class Ispb : SimpleValueObject<string>
{
    public const int QuantidadeDigitos = 8;

    private Ispb(string value) : base(value)
    {
    }

    public static Result<Ispb> Criar(string? ispb)
    {
        return Result
            .SuccessIf(
                ispb is { Length: QuantidadeDigitos } && ispb.All(char.IsAsciiDigit),
                ispb!,
                $"O ISPB deve ter {QuantidadeDigitos} dígitos")
            .Map(v => new Ispb(v));
    }

    public static explicit operator Ispb(string? ispb) => Criar(ispb).Value;
}
