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

    /// <summary>O relatório com as contagens de cada recorte das <paramref name="transacoes"/>.</summary>
    public static RelatorioAvaliacao De(
        IReadOnlyList<TransacaoAvaliada> transacoes,
        int quantidadeDespesasComTransacaoForaDoMes,
        UsoTokens uso)
    {
        TransacaoAvaliada[] comVinculoNoMes = transacoes.Where(t => t.Grupo == GrupoAvaliacao.ComVinculoNoMes).ToArray();
        TransacaoAvaliada[] naTaxa = transacoes.Where(t => t.Grupo != GrupoAvaliacao.ForaDoMes).ToArray();

        return new RelatorioAvaliacao(
            ContagemAvaliacao.De(comVinculoNoMes),
            ContagemAvaliacao.De(transacoes.Where(t => t.Grupo == GrupoAvaliacao.SemVinculo)),
            ContagemAvaliacao.De(transacoes.Where(t => t.Grupo == GrupoAvaliacao.ForaDoMes)),
            NivelConfianca.List.ToDictionary(nivel => nivel, nivel => ContagemAvaliacao.De(naTaxa.Where(t => t.Confianca == nivel))),
            NivelConfianca.LimiaresVinculoAutomatico.ToDictionary(
                limiar => limiar,
                limiar => ContagemAvaliacao.De(transacoes.Where(t => t.LimiaresVinculoAutomatico.Contains(limiar)))),
            ContagemAvaliacao.De(comVinculoNoMes.Where(t => t.ApenasDocumento)),
            quantidadeDespesasComTransacaoForaDoMes,
            transacoes,
            uso);
    }

    /// <summary>
    /// Os <paramref name="relatorios"/> de meses diferentes num só. As taxas saem das contagens somadas, e não da média das
    /// taxas, que daria o mesmo peso a um mês com um caso e a um com trinta. Nada conta duas vezes: cada transação está
    /// num mês só, o da data dela, e cada despesa do gabarito também.
    /// </summary>
    public static RelatorioAvaliacao Somar(IReadOnlyCollection<RelatorioAvaliacao> relatorios)
    {
        return De(
            relatorios.SelectMany(relatorio => relatorio.Transacoes).ToArray(),
            relatorios.Sum(relatorio => relatorio.QuantidadeDespesasComTransacaoForaDoMes),
            new UsoTokens(relatorios.Sum(relatorio => relatorio.Uso.Entrada), relatorios.Sum(relatorio => relatorio.Uso.Saida)));
    }
}
