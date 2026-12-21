namespace ControleFinanceiro.Application.OpenFinance;

/// <summary>
/// O relato de uma sincronização com o Open Finance, para quem a pediu montar a própria resposta: as conexões
/// configuradas, na ordem da fonte. Nada do conteúdo dos lançamentos entra nele.
/// </summary>
public sealed record class SincronizacaoDto(IReadOnlyList<ConexaoSincronizadaDto> Conexoes);
