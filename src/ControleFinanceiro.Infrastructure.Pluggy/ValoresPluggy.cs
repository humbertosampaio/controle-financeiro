using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Infrastructure.Pluggy;

/// <summary>
/// A Pluggy manda os valores em <see cref="double"/>, que não guarda centavos exatos: 0,1 + 0,2 não dá 0,3. O valor
/// vira <see cref="decimal"/> arredondado em 2 casas, que é o que o banco informou.
/// </summary>
internal static class ValoresPluggy
{
    private const int CasasCentavos = 2;

    public static Reais ObterReais(double valor) => Math.Round((decimal)valor, CasasCentavos, MidpointRounding.AwayFromZero);
}
