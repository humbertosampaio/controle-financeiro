using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Application.OpenFinance;

/// <summary>As faturas fechadas lidas de um cartão na sincronização.</summary>
/// <param name="Periodo">O período em que as faturas foram lidas.</param>
/// <param name="JaImportadas">Quantas faturas lidas já tinham sido importadas, e não foram regravadas.</param>
/// <param name="Novas">As faturas lidas ainda não importadas, em ordem de vencimento.</param>
/// <param name="DiferencasTotal">
/// Das faturas lidas que estão importadas, novas ou antigas, as que não somam o total que o banco cobrou, em ordem de
/// vencimento.
/// </param>
public sealed record class FaturasCartaoDto(
    Periodo Periodo,
    int JaImportadas,
    IReadOnlyList<FaturaSincronizadaDto> Novas,
    IReadOnlyList<DiferencaTotalFatura> DiferencasTotal);
