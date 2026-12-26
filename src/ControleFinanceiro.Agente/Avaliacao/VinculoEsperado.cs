using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Agente.Avaliacao;

/// <summary>Um par do gabarito: a transação do vínculo confirmado da despesa prevista, com as marcas do mês.</summary>
/// <param name="ApenasDocumento">A transação identifica o beneficiário da despesa apenas pelo documento mascarado.</param>
public sealed record VinculoEsperado(
    IdTransacao IdTransacao,
    IdDespesa IdDespesa,
    bool DespesaNoMes,
    bool TransacaoNoMes,
    bool ApenasDocumento);
