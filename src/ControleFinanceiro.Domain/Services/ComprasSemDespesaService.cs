using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Decide quais linhas de uma mesma <see cref="ChaveCompraParcelada"/> ainda não têm despesa. Cada despesa existente cobre
/// uma linha: primeiro a que a cobrou, depois a do valor que ela projeta, de preferência com o mesmo texto, e, sem nenhuma
/// delas, a de menor valor, como nas rodadas do <see cref="EmparelhamentoParcelasService"/>.
/// </summary>
internal static class ComprasSemDespesaService
{
    /// <param name="linhasFatura">As linhas da fatura com a <paramref name="chave"/>, ao menos uma.</param>
    /// <param name="parceladas">Todas as despesas parceladas do usuário; as de outra chave são ignoradas.</param>
    /// <returns>As linhas sem despesa, na ordem da fatura.</returns>
    public static IReadOnlyList<CompraParceladaCartao> Listar(
        IEnumerable<CompraParceladaCartao> linhasFatura,
        ChaveCompraParcelada chave,
        IEnumerable<DespesaParcelada> parceladas)
    {
        // O número é escolhido antes de descontar: sem isso, duas parcelas da mesma compra na fatura virariam duas despesas.
        List<CompraParceladaCartao> linhas = ListarLinhasNumeroMaisFrequente(linhasFatura);
        List<DespesaParcelada> existentes = parceladas.Where(d => d.EhDaCompra(chave)).ToList();

        Descontar(linhas, existentes, (despesa, linha) => despesa.FoiCobradaPor(linha));
        Descontar(linhas, existentes, (despesa, linha) => ProjetaValor(despesa, linha) && despesa.TemTextoCompra(linha.Compra));
        Descontar(linhas, existentes, ProjetaValor);

        foreach (CompraParceladaCartao linha in linhas.OrderBy(l => l.Compra.ValorAbsoluto).Take(existentes.Count).ToArray())
            linhas.Remove(linha);

        return linhas;

        static bool ProjetaValor(DespesaParcelada despesa, CompraParceladaCartao linha) =>
            despesa.ProjetaValorCompra(linha.Compra, linha.Parcela.Numero);
    }

    /// <summary>
    /// As linhas do número de parcela que mais aparece. No empate fica o menor número, porque ele só marca como pagas as
    /// parcelas que certamente vieram antes.
    /// </summary>
    private static List<CompraParceladaCartao> ListarLinhasNumeroMaisFrequente(IEnumerable<CompraParceladaCartao> linhasFatura)
    {
        return linhasFatura
            .GroupBy(l => l.Parcela.Numero)
            .OrderByDescending(numero => numero.Count())
            .ThenBy(numero => numero.Key)
            .First()
            .ToList();
    }

    /// <summary>Tira das duas listas cada despesa que cobre uma linha, junto com a linha.</summary>
    private static void Descontar(
        List<CompraParceladaCartao> linhas,
        List<DespesaParcelada> existentes,
        Func<DespesaParcelada, CompraParceladaCartao, bool> cobre)
    {
        foreach (DespesaParcelada despesa in existentes.ToArray())
        {
            if (linhas.Find(linha => cobre(despesa, linha)) is not CompraParceladaCartao coberta)
                continue;

            linhas.Remove(coberta);
            existentes.Remove(despesa);
        }
    }
}
