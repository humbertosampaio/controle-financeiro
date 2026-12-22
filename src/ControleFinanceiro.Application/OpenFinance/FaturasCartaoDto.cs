using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Application.OpenFinance;

/// <summary>As faturas fechadas lidas de um cartão na sincronização.</summary>
/// <param name="Periodo">O período em que as faturas foram lidas.</param>
/// <param name="JaImportadas">Quantas faturas lidas já tinham sido importadas, e foram puladas.</param>
/// <param name="Novas">As faturas lidas ainda não importadas, em ordem de vencimento.</param>
public sealed record class FaturasCartaoDto(Periodo Periodo, int JaImportadas, IReadOnlyList<FaturaSincronizadaDto> Novas);
