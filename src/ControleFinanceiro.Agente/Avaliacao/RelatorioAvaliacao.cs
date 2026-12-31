using ControleFinanceiro.Agente.Conversa;
using ControleFinanceiro.Domain.Sugestoes;

namespace ControleFinanceiro.Agente.Avaliacao;

/// <summary>
/// O resultado de uma avaliação: a contagem de cada grupo, a de cada nível de confiança, a de cada limiar do vínculo
/// automático e a do efeito da máscara, o detalhe de cada transação e os tokens. Só ids, resultados e números, sem texto
/// de transação nem de despesa.
/// </summary>
/// <param name="PorConfianca">Os acertos, erros e sugestões indevidas de cada nível, nos grupos com e sem vínculo no mês.</param>
/// <param name="PorLimiarVinculoAutomatico">
/// As sugestões que o agente mandaria gravar com cada um dos <see cref="NivelConfianca.LimiaresVinculoAutomatico"/>, nos
/// três grupos: no fora do mês, o vínculo errado também seria mandado gravar.
/// </param>
/// <param name="ApenasDocumento">O grupo com vínculo no mês, só das transações ligadas ao beneficiário pelo documento.</param>
/// <param name="QuantidadeDespesasComTransacaoForaDoMes">As despesas do mês cuja transação do gabarito é de outro mês.</param>
public sealed record RelatorioAvaliacao(
    ContagemAvaliacao ComVinculoNoMes,
    ContagemAvaliacao SemVinculo,
    ContagemAvaliacao ForaDoMes,
    IReadOnlyDictionary<NivelConfianca, ContagemAvaliacao> PorConfianca,
    IReadOnlyDictionary<NivelConfianca, ContagemAvaliacao> PorLimiarVinculoAutomatico,
    ContagemAvaliacao ApenasDocumento,
    int QuantidadeDespesasComTransacaoForaDoMes,
    IReadOnlyList<TransacaoAvaliada> Transacoes,
    UsoTokens Uso)
{
    /// <summary>Os acertos sobre o grupo com vínculo no mês, ou nulo quando ele está vazio.</summary>
    public decimal? TaxaAcerto => ComVinculoNoMes.TaxaAcerto;
}
