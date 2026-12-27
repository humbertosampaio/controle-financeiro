using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Agente.Vinculacao;

/// <summary>O vínculo que o usuário escolheu e o agente gravou. A decisão é dele: a confiança da sugestão não se aplica.</summary>
public sealed record VinculoEscolhidoGravado(IdTransacao IdTransacao, IdDespesa IdDespesa);
