using ControleFinanceiro.Domain.Sugestoes;

namespace ControleFinanceiro.Agente.Vinculacao;

/// <summary>Uma sugestão aceita que não virou vínculo e depende da confirmação do usuário.</summary>
/// <param name="Falha">
/// Por que o servidor não gravou, ou por que não se pôde perguntar. Nulo quando nem se tentou gravar: sem limiar,
/// abaixo dele ou com alternativas, e sem uma escolha do usuário.
/// </param>
public sealed record SugestaoPendente(SugestaoVinculo Sugestao, string? Falha);
