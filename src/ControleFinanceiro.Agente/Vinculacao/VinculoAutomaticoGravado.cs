using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Agente.Vinculacao;

/// <summary>O vínculo que o agente gravou sem perguntar, com a confiança da sugestão de que ele nasceu.</summary>
public sealed record VinculoAutomaticoGravado(IdTransacao IdTransacao, IdDespesa IdDespesa, NivelConfianca Confianca);
