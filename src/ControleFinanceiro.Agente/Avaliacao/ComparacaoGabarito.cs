using ControleFinanceiro.Agente.Conversa;
using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Agente.Avaliacao;

/// <summary>
/// Compara as decisões de uma conversa com o gabarito. O universo são as transações que a conversa listou: as que
/// receberam sugestão, as registradas sem sugestão e as não avaliadas do relato. Cada uma cai num grupo pelo par do
/// gabarito, e o resultado sai da decisão diante dele.
/// </summary>
public static class ComparacaoGabarito
{
    public static RelatorioAvaliacao Comparar(
        IReadOnlyCollection<VinculoEsperado> gabarito,
        IReadOnlyCollection<SugestaoVinculo> sugestoes,
        RelatoConciliacao relato)
    {
        Dictionary<IdTransacao, VinculoEsperado> paresTransacaoMes = gabarito
            .Where(vinculo => vinculo.TransacaoNoMes)
            .ToDictionary(vinculo => vinculo.IdTransacao);
        Dictionary<IdTransacao, SugestaoVinculo> sugestoesPorTransacao = sugestoes.ToDictionary(sugestao => sugestao.IdTransacao);
        HashSet<IdTransacao> semSugestao = relato.SemSugestao.Select(transacao => transacao.IdTransacao).ToHashSet();

        TransacaoAvaliada[] transacoes = sugestoesPorTransacao.Keys
            .Concat(semSugestao)
            .Concat(relato.NaoAvaliadas)
            .Distinct()
            .Select(id => Avaliar(
                id,
                paresTransacaoMes.GetValueOrDefault(id),
                sugestoesPorTransacao.GetValueOrDefault(id),
                semSugestao.Contains(id)))
            .ToArray();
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
            gabarito.Count(vinculo => vinculo.DespesaNoMes && !vinculo.TransacaoNoMes),
            transacoes,
            relato.Uso);
    }

    private static TransacaoAvaliada Avaliar(IdTransacao idTransacao, VinculoEsperado? par, SugestaoVinculo? sugestao, bool registradaSemSugestao)
    {
        GrupoAvaliacao grupo = Grupo(par);
        ResultadoAvaliacao resultado = (sugestao, registradaSemSugestao) switch
        {
            (SugestaoVinculo, _) when par is null => ResultadoAvaliacao.SugestaoIndevida,
            (SugestaoVinculo s, _) => s.IdDespesa == par!.IdDespesa ? ResultadoAvaliacao.Acerto : ResultadoAvaliacao.Erro,
            (null, true) => ResultadoAvaliacao.SemSugestao,
            _ => ResultadoAvaliacao.NaoAvaliada,
        };

        return new TransacaoAvaliada(
            idTransacao,
            grupo,
            par?.IdDespesa,
            sugestao?.IdDespesa,
            sugestao?.Confianca,
            sugestao is null ? [] : NivelConfianca.LimiaresVinculoAutomatico.Where(sugestao.PermiteVinculoAutomatico).ToArray(),
            resultado,
            par?.ApenasDocumento ?? false);
    }

    private static GrupoAvaliacao Grupo(VinculoEsperado? par)
    {
        if (par is null)
            return GrupoAvaliacao.SemVinculo;

        return par.DespesaNoMes ? GrupoAvaliacao.ComVinculoNoMes : GrupoAvaliacao.ForaDoMes;
    }
}
