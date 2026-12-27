using ControleFinanceiro.Domain.Despesas;

namespace ControleFinanceiro.Agente.Vinculacao;

/// <summary>Uma despesa que a transação da sugestão pode pagar ou cobrar.</summary>
/// <param name="Resumo">O vínculo em uma frase, como a prévia do servidor o escreveu: é o texto que a confirmação leva de volta, sem alteração.</param>
public sealed record OpcaoVinculo(IdDespesa IdDespesa, string Resumo);
