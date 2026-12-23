using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Agente.Conversa;

/// <summary>
/// O que uma conciliação fez: quantas sugestões foram aceitas e entregues, as transações registradas sem sugestão, as
/// listadas que o modelo não tratou ou cuja prévia o servidor não fez e os tokens gastos.
/// </summary>
public sealed record RelatoConciliacao(
    int QuantidadeAceitas,
    IReadOnlyList<TransacaoSemSugestao> SemSugestao,
    IReadOnlyList<IdTransacao> NaoAvaliadas,
    UsoTokens Uso);

