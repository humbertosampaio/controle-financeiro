using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;

namespace ControleFinanceiro.Application.Transferencias;

/// <summary>
/// O candidato que o <see cref="CandidatosTransferenciaPropriaAppService"/> apontou, com as duas
/// transações do par já carregadas.
/// </summary>
/// <param name="Saida">A transação do <see cref="ParTransferenciaPropria.IdSaida"/>.</param>
/// <param name="Entrada">A transação do <see cref="ParTransferenciaPropria.IdEntrada"/>.</param>
public sealed record CandidatoTransferenciaPropriaDto(
    CandidatoTransferenciaPropria Candidato,
    TransacaoConta Saida,
    TransacaoConta Entrada);
