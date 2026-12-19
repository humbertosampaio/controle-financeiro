using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Os textos de beneficiário das saídas de um extrato ou de uma fatura que ainda não são alias de nenhum beneficiário do usuário. A prévia
/// os lista, e a importação os conta: a transação entra assim mesmo, e a despesa do cartão espera o alias.
/// </summary>
public static class AliasesBeneficiarioPendentesService
{
    /// <param name="beneficiariosDoUsuario">Todos os beneficiários do usuário, e só os dele.</param>
    /// <param name="lancamentos">Os lançamentos, na ordem da fonte.</param>
    /// <returns>
    /// Um alias por forma normalizada, com o texto original da primeira vez que ela aparece, na ordem dos lançamentos. O
    /// lançamento sem texto (a entrada, o boleto) fica de fora, assim como o texto que fica vazio depois de normalizado.
    /// </returns>
    /// <exception cref="ArgumentException">Quando a lista traz um beneficiário de outro usuário.</exception>
    public static IReadOnlyList<Alias> Listar(
        IdUsuario idUsuario,
        IReadOnlyCollection<Beneficiario> beneficiariosDoUsuario,
        IEnumerable<Lancamento> lancamentos)
    {
        beneficiariosDoUsuario.ConferirDono(idUsuario, nameof(beneficiariosDoUsuario));

        return lancamentos
            .Select(l => l.AliasTextoBeneficiario)
            .OfType<Alias>()
            .Distinct()
            .Where(alias => beneficiariosDoUsuario.All(b => !b.PossuiAlias(alias)))
            .ToList();
    }

    /// <summary>
    /// A fila dos textos sem alias nas transações já gravadas, das duas origens: um item por texto, com quantas saídas o
    /// trazem e a data da mais recente, da pendência mais recente à mais antiga.
    /// </summary>
    /// <param name="beneficiariosDoUsuario">Todos os beneficiários do usuário, e só os dele.</param>
    /// <param name="transacoes">As transações do usuário; a entrada e o texto que já é alias ficam de fora.</param>
    /// <exception cref="ArgumentException">Quando a lista traz um beneficiário ou uma transação de outro usuário.</exception>
    public static IReadOnlyList<PendenciaBeneficiario> ListarPendencias(
        IdUsuario idUsuario,
        IReadOnlyCollection<Beneficiario> beneficiariosDoUsuario,
        IEnumerable<Transacao> transacoes)
    {
        beneficiariosDoUsuario.ConferirDono(idUsuario, nameof(beneficiariosDoUsuario));
        Transacao[] transacoesUsuario = transacoes.ToArray();
        transacoesUsuario.ConferirDono(idUsuario, nameof(transacoes));

        return transacoesUsuario
            .Where(t => t.AliasTextoBeneficiario is Alias alias && beneficiariosDoUsuario.All(b => !b.PossuiAlias(alias)))
            .GroupBy(t => t.AliasTextoBeneficiario!)
            .Select(texto => new PendenciaBeneficiario(texto.Key, texto.Count(), texto.Max(t => t.Data)))
            .OrderByDescending(p => p.DataMaisRecente)
            .ToArray();
    }
}
