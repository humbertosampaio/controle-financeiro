namespace ControleFinanceiro.Domain.Cartoes;

/// <summary>O ciclo dos cartões que a importação cria, com a origem que diz se veio das faturas ou é o padrão.</summary>
/// <param name="Ciclo">O ciclo estimado das faturas, ou o <see cref="CicloFatura.Padrao"/>.</param>
/// <param name="Origem">
/// <see cref="OrigemCicloFatura.OpenFinance"/> quando o ciclo veio das faturas, e <see cref="OrigemCicloFatura.Padrao"/>
/// quando é o padrão.
/// </param>
public sealed record class CicloEstimado(CicloFatura Ciclo, OrigemCicloFatura Origem);
