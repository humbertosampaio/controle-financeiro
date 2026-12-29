using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Liga às recorrentes no crédito as compras que a fatura importada trouxe antes de a despesa do mês ser gerada. Interno ao
/// <see cref="GeracaoDespesasDoMesService"/>, que confere o dono das listas e chama os dois métodos na ordem certa.
/// </summary>
internal static class LigacaoRecorrenteService
{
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

    /// <summary>
    /// As recorrentes que ainda têm compra candidata na fatura. Vem depois do <see cref="Ligar"/>: a compra que ele ligou a outra
    /// recorrente não deixa dúvida.
    /// </summary>
    /// <param name="naoLigadas">As recorrentes que o <see cref="Ligar"/> deixou sem despesa.</param>
    internal static IReadOnlyList<DespesaRecorrente> ListarAConfirmar(
        IReadOnlyCollection<DespesaRecorrente> naoLigadas,
        CartoesUsuario cartoesUsuario,
        IReadOnlyCollection<DespesaAdiada> adiadasDoMes,
        MesReferencia mesReferencia)
    {
        return naoLigadas
            .Where(recorrente => ListarCandidatas(recorrente, cartoesUsuario, adiadasDoMes, mesReferencia).Any())
            .ToArray();
    }

    /// <summary>
    /// As compras candidatas do beneficiário da recorrente na fatura do cartão dela. Lê a recorrente, os cartões e as despesas, por
    /// isso mora aqui.
    /// </summary>
    private static IEnumerable<DespesaAdiada> ListarCandidatas(
        DespesaRecorrente recorrente,
        CartoesUsuario cartoesUsuario,
        IReadOnlyCollection<DespesaAdiada> adiadasDoMes,
        MesReferencia mesReferencia)
    {
        if (recorrente.IdCartao is not IdCartao idCartao)
            throw new ArgumentException("Só a despesa recorrente no crédito tem compra na fatura.", nameof(recorrente));

        FaturaCartao fatura = FaturaCartao.DoCartao(idCartao, cartoesUsuario, mesReferencia);

        return adiadasDoMes.Where(despesa => despesa.EhCompraCandidata(fatura, recorrente.IdBeneficiario));
    }
}
