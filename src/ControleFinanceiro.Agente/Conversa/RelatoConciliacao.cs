using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Agente.Conversa;

/// <summary>
/// O que uma conversa de conciliação fez: as sugestões aceitas e entregues, na ordem em que o modelo as registrou, as
/// transações registradas sem sugestão, as listadas que o modelo não tratou ou cuja prévia o servidor não fez e os tokens
/// gastos.
/// </summary>
public sealed record RelatoConciliacao(
    IReadOnlyList<SugestaoVinculo> Aceitas,
    IReadOnlyList<TransacaoSemSugestao> SemSugestao,
    IReadOnlyList<IdTransacao> NaoAvaliadas,
    UsoTokens Uso);

