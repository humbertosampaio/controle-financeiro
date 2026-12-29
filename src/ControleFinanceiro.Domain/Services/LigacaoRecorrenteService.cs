using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Liga às recorrentes no crédito as compras que a fatura importada trouxe. A compra nasce como despesa avulsa, e a ligação a
/// transforma, no lugar, na despesa da recorrente no mês. A idempotência vem do estado: a segunda chamada não liga mais nada.
/// </summary>
public static class LigacaoRecorrenteService
{
    /// <summary>
    /// Liga as compras de todos os meses com fatura importada, cada mês sozinho. A recorrente fica de fora do mês em que ainda não
    /// é vigente e daquele em que já tem despesa.
    /// </summary>
    /// <param name="recorrentes">Todas as despesas recorrentes do usuário: sem uma delas, a compra que serve a duas não aparece.</param>
    /// <param name="cartoesUsuario">Todos os cartões do usuário, entre eles o de cada recorrente no crédito.</param>
    /// <param name="adiadas">Todas as despesas adiadas do usuário, com os estornos já registrados. As que forem ligadas mudam.</param>
    /// <param name="importacoesFaturas">Todas as importações de fatura do usuário.</param>
    /// <returns>As despesas ligadas.</returns>
    /// <exception cref="ArgumentException">
    /// Quando uma das listas traz item de outro usuário ou o cartão de uma recorrente no crédito não está na lista: é bug de
    /// quem chama.
    /// </exception>
    public static IReadOnlyList<DespesaAdiada> LigarCompras(
        IdUsuario idUsuario,
        IReadOnlyCollection<DespesaRecorrente> recorrentes,
        CartoesUsuario cartoesUsuario,
        IReadOnlyCollection<DespesaAdiada> adiadas,
        IReadOnlyCollection<ImportacaoFatura> importacoesFaturas)
    {
        recorrentes.ConferirDono(idUsuario, nameof(recorrentes));
        cartoesUsuario.ConferirDono(idUsuario, nameof(cartoesUsuario));
        adiadas.ConferirDono(idUsuario, nameof(adiadas));
        importacoesFaturas.ConferirDono(idUsuario, nameof(importacoesFaturas));

        ILookup<MesReferencia, DespesaAdiada> adiadasPorMes = adiadas.ToLookup(despesa => despesa.MesReferencia);

        List<DespesaAdiada> ligadas = [];
        foreach (MesReferencia mes in importacoesFaturas.Select(importacao => importacao.MesVencimento).Distinct())
        {
            DespesaAdiada[] adiadasDoMes = adiadasPorMes[mes].ToArray();
            DespesaRecorrente[] recorrentesSemDespesa = ListarRecorrentesSemDespesaNoMes(recorrentes, adiadasDoMes, mes)
                .Where(recorrente => TemFaturaImportada(recorrente, cartoesUsuario, importacoesFaturas, mes))
                .ToArray();

            ligadas.AddRange(Ligar(recorrentesSemDespesa, cartoesUsuario, adiadasDoMes, mes));
        }

        return ligadas;
    }

    /// <summary>
    /// Verdadeiro quando a recorrente é no crédito e a fatura do cartão dela que vence no mês já foi importada, por qualquer
    /// final. Lê a recorrente, os cartões e as importações, por isso mora aqui.
    /// </summary>
    /// <exception cref="ArgumentException">Quando o cartão da recorrente no crédito não está na lista.</exception>
    public static bool TemFaturaImportada(
        DespesaRecorrente recorrente,
        CartoesUsuario cartoesUsuario,
        IEnumerable<ImportacaoFatura> importacoesFaturas,
        MesReferencia mesReferencia)
    {
        return recorrente.IdCartao is IdCartao idCartao
            && FaturaCartao.DoCartao(idCartao, cartoesUsuario, mesReferencia).FoiImportadaNoMes(importacoesFaturas);
    }

    /// <summary>
    /// Se alguma compra da fatura do mês pode ser a da recorrente, mesmo fora da margem de valor dela. Depois da ligação, a compra
    /// que foi ligada a outra recorrente não conta.
    /// </summary>
    /// <param name="recorrente">Uma recorrente no crédito sem despesa no mês.</param>
    /// <exception cref="ArgumentException">Quando a recorrente não é no crédito ou o cartão dela não está na lista.</exception>
    internal static bool PossuiCompraCandidata(
        DespesaRecorrente recorrente,
        CartoesUsuario cartoesUsuario,
        IEnumerable<DespesaAdiada> adiadasDoMes,
        MesReferencia mesReferencia)
    {
        return ListarCandidatas(recorrente, cartoesUsuario, adiadasDoMes, mesReferencia).Any();
    }

    /// <summary>
    /// Liga cada compra à recorrente dela quando não há dúvida: a recorrente aceita uma compra só, com o valor dentro da margem
    /// dela, e nenhuma outra recorrente aceita a mesma. Primeiro decide para todas e depois liga, então a ordem das
    /// recorrentes não muda o resultado.
    /// </summary>
    /// <param name="recorrentes">
    /// Todas as recorrentes no crédito sem despesa no mês cuja fatura do mês foi importada: sem uma delas, a compra que serve
    /// a duas não aparece.
    /// </param>
    /// <returns>As despesas ligadas.</returns>
    internal static IReadOnlyList<DespesaAdiada> Ligar(
        IReadOnlyCollection<DespesaRecorrente> recorrentes,
        CartoesUsuario cartoesUsuario,
        IReadOnlyCollection<DespesaAdiada> adiadasDoMes,
        MesReferencia mesReferencia)
    {
        IEnumerable<(DespesaRecorrente Recorrente, DespesaAdiada Compra)> paresDentroDaMargem = recorrentes
            .SelectMany(recorrente => ListarCandidatas(recorrente, cartoesUsuario, adiadasDoMes, mesReferencia)
                .Where(compra => recorrente.ValorEstaProximoDe(compra.ValorVigente))
                .Select(compra => (Recorrente: recorrente, Compra: compra)));

        ParesUnicos<DespesaRecorrente, DespesaAdiada> paresSemDuvida = new(paresDentroDaMargem);

        foreach ((DespesaRecorrente recorrente, DespesaAdiada compra) in paresSemDuvida)
            compra.LigarRecorrente(recorrente.Id, recorrente.IdCategoria);

        return paresSemDuvida.Select(par => par.Segundo).ToArray();
    }

    /// <summary>As recorrentes vigentes no mês que não têm despesa nele. Lê as recorrentes e as despesas, por isso mora aqui.</summary>
    private static DespesaRecorrente[] ListarRecorrentesSemDespesaNoMes(
        IReadOnlyCollection<DespesaRecorrente> recorrentes,
        DespesaAdiada[] adiadasDoMes,
        MesReferencia mesReferencia)
    {
        HashSet<IdDespesaRecorrente> idsComDespesa = adiadasDoMes
            .Select(despesa => despesa.IdDespesaRecorrente)
            .OfType<IdDespesaRecorrente>()
            .ToHashSet();

        return recorrentes
            .Where(recorrente => recorrente.EstaVigenteEm(mesReferencia))
            .Where(recorrente => !idsComDespesa.Contains(recorrente.Id))
            .ToArray();
    }

    /// <summary>
    /// As compras candidatas do beneficiário da recorrente na fatura do cartão dela. Lê a recorrente, os cartões e as despesas, por
    /// isso mora aqui.
    /// </summary>
    private static IEnumerable<DespesaAdiada> ListarCandidatas(
        DespesaRecorrente recorrente,
        CartoesUsuario cartoesUsuario,
        IEnumerable<DespesaAdiada> adiadasDoMes,
        MesReferencia mesReferencia)
    {
        if (recorrente.IdCartao is not IdCartao idCartao)
            throw new ArgumentException("Só a despesa recorrente no crédito tem compra na fatura.", nameof(recorrente));

        FaturaCartao fatura = FaturaCartao.DoCartao(idCartao, cartoesUsuario, mesReferencia);

        return adiadasDoMes.Where(despesa => despesa.EhCompraCandidata(fatura, recorrente.IdBeneficiario));
    }
}
