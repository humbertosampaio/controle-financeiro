namespace ControleFinanceiro.Agente.Avaliacao;

/// <summary>Quantas transações de um recorte deram cada resultado.</summary>
public sealed record ContagemAvaliacao(int Acerto, int Erro, int SemSugestao, int NaoAvaliada, int SugestaoIndevida)
{
    public int Total => Acerto + Erro + SemSugestao + NaoAvaliada + SugestaoIndevida;

    /// <summary>
    /// Os acertos sobre o total, ou nulo no recorte vazio. Só tem sentido nos recortes do grupo com vínculo no mês: no sem
    /// vínculo, o certo é o sem sugestão.
    /// </summary>
    public decimal? TaxaAcerto => Total == 0 ? null : (decimal)Acerto / Total;

    public static ContagemAvaliacao De(IEnumerable<TransacaoAvaliada> transacoes)
    {
        TransacaoAvaliada[] lista = transacoes.ToArray();

        return new ContagemAvaliacao(
            lista.Count(t => t.Resultado == ResultadoAvaliacao.Acerto),
            lista.Count(t => t.Resultado == ResultadoAvaliacao.Erro),
            lista.Count(t => t.Resultado == ResultadoAvaliacao.SemSugestao),
            lista.Count(t => t.Resultado == ResultadoAvaliacao.NaoAvaliada),
            lista.Count(t => t.Resultado == ResultadoAvaliacao.SugestaoIndevida));
    }
}
