using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Despesas;

/// <summary>
/// Quanto o valor de uma compra pode se afastar, para mais ou para menos, do valor de referência e ainda ser próximo
/// dele, em porcentagem da referência.
/// </summary>
public sealed class MargemValor : SimpleValueObject<decimal>
{
    public const decimal Minimo = 0m;
    public const decimal Maximo = 100m;
    private const int CasasDecimais = 2;

    private MargemValor(decimal value) : base(value)
    {
    }

    public static Result<MargemValor> Criar(decimal porcentagem)
    {
        return Result.SuccessIf(
            EstaNoIntervalo(porcentagem) && RespeitaCasasDecimais(porcentagem),
            value: new MargemValor(porcentagem),
            string.Create(
                AppDefaults.CulturaPtBr,
                $"A margem de valor deve ser uma porcentagem entre {Minimo} e {Maximo}, com até {CasasDecimais} casas decimais. Valor fornecido: {porcentagem}"));
    }

    /// <summary>
    /// Se <paramref name="valor"/> está dentro da margem em torno de <paramref name="referencia"/>, com os limites
    /// incluídos e sem arredondá-los. A margem zero aceita só o valor igual.
    /// </summary>
    public bool Aceita(ReaisNaoNegativo referencia, ReaisNaoNegativo valor)
    {
        decimal diferencaMaxima = referencia * Value / 100m;
        return decimal.Abs(valor - referencia) <= diferencaMaxima;
    }

    public static explicit operator MargemValor(decimal porcentagem) => Criar(porcentagem).Value;

    private static bool EstaNoIntervalo(decimal porcentagem) => porcentagem is >= Minimo and <= Maximo;

    private static bool RespeitaCasasDecimais(decimal porcentagem) => decimal.Round(porcentagem, CasasDecimais) == porcentagem;
}
