using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Agente.Avaliacao;

/// <summary>O resultado da avaliação de uma transação listada: só ids, o resultado, a confiança e as marcas.</summary>
/// <param name="IdDespesaEsperada">A despesa do gabarito, ou nulo quando não há par.</param>
/// <param name="IdDespesaSugerida">A despesa que o agente sugeriu, ou nulo quando ele não sugeriu.</param>
/// <param name="Confianca">A confiança da sugestão, ou nulo quando ele não sugeriu.</param>
/// <param name="LimiaresVinculoAutomatico">
/// Os limiares com que o agente mandaria gravar a sugestão sem perguntar. Vazio sem sugestão, com alternativa ou com
/// confiança baixa.
/// </param>
/// <param name="ApenasDocumento">O par do gabarito tem a transação ligada ao beneficiário apenas pelo documento.</param>
public sealed record TransacaoAvaliada(
    IdTransacao IdTransacao,
    GrupoAvaliacao Grupo,
    IdDespesa? IdDespesaEsperada,
    IdDespesa? IdDespesaSugerida,
    NivelConfianca? Confianca,
    IReadOnlyList<NivelConfianca> LimiaresVinculoAutomatico,
    ResultadoAvaliacao Resultado,
    bool ApenasDocumento);
