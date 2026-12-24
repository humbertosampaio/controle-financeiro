using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Confere se os lançamentos gravados de cada fatura importada somam o total que o banco cobrou nela, e aponta quanto
/// falta ou sobra. Não altera nada.
/// </summary>
public static class ConferenciaTotalFaturaService
{
    /// <param name="faturas">As faturas lidas da fonte, com o total que o banco cobrou.</param>
    /// <param name="cartoesUsuario">Todos os cartões do usuário, e só os dele.</param>
    /// <param name="importacoesFatura">As importações de fatura do usuário.</param>
    /// <param name="transacoesFaturas">As transações gravadas do usuário que vieram das faturas dos meses de vencimento lidos.</param>
    /// <returns>As diferenças das faturas que não fecham, na ordem das faturas recebidas.</returns>
    /// <remarks>
    /// Só é conferida a fatura que alguma importação trouxe (<see cref="ImportacaoFatura.TrouxeFatura"/>): a que não foi
    /// importada, ou que foi com outra data no mesmo mês, não tem o que comparar. A soma é a do gravado
    /// (<see cref="FaturaCartao.CalcularTotal"/>), e não a dos lançamentos da fatura lida: a fonte pode deixar de devolver
    /// uma parcela antiga que já foi gravada.
    /// </remarks>
    /// <exception cref="ArgumentException">Quando os cartões, uma importação ou uma transação são de outro usuário.</exception>
    public static IReadOnlyList<DiferencaTotalFatura> Conferir(
        IdUsuario idUsuario,
        IEnumerable<FaturaOpenFinance> faturas,
        CartoesUsuario cartoesUsuario,
        IReadOnlyCollection<ImportacaoFatura> importacoesFatura,
        IReadOnlyCollection<TransacaoCartao> transacoesFaturas)
    {
        cartoesUsuario.ConferirDono(idUsuario, nameof(cartoesUsuario));
        importacoesFatura.ConferirDono(idUsuario, nameof(importacoesFatura));
        transacoesFaturas.ConferirDono(idUsuario, nameof(transacoesFaturas));

        List<DiferencaTotalFatura> diferencas = [];

        foreach (FaturaOpenFinance fatura in faturas)
        {
            FaturaCartao faturaCartao = cartoesUsuario.ObterFaturaCartao(fatura);

            if (!importacoesFatura.TrouxeramFatura(faturaCartao))
                continue;

            fatura
                .ConferirTotalCom(faturaCartao.CalcularTotal(transacoesFaturas))
                .TapError(diferencas.Add);
        }

        return diferencas;
    }
}
