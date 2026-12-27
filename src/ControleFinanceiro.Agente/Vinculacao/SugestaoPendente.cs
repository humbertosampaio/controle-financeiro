using ControleFinanceiro.Domain.Sugestoes;

namespace ControleFinanceiro.Agente.Vinculacao;

/// <summary>Uma sugestão aceita que não virou vínculo e depende da confirmação do usuário.</summary>
/// <param name="Falha">Por que o servidor não gravou, ou nulo quando nem se tentou: sem limiar, abaixo dele ou com alternativas.</param>
public sealed record SugestaoPendente(SugestaoVinculo Sugestao, string? Falha);
