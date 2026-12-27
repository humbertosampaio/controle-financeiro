using ControleFinanceiro.Agente.Conversa;
using ControleFinanceiro.Agente.Vinculacao;

namespace ControleFinanceiro.Agente;

/// <summary>O que uma conciliação fez: o relato da conversa e o que foi feito das sugestões aceitas nela.</summary>
public sealed record ResultadoConciliacao(RelatoConciliacao Relato, VinculacaoSugestoes Vinculacao);
