using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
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
    /// trazem e a data da mais recente, da pendência mais recente à mais antiga. Fica de fora a saída que não pode ser despesa
    /// (<see cref="ConferenciaSaidaService.PodePagarOuCobrarDespesa"/>): numa transferência própria, quem a recebeu foi o
    /// próprio usuário, e no aporte, uma empresa dele.
    /// </summary>
    /// <param name="beneficiariosDoUsuario">Todos os beneficiários do usuário, e só os dele.</param>
    /// <param name="transacoes">As transações do usuário; a entrada e o texto que já é alias ficam de fora.</param>
    /// <param name="transferenciasProprias">Todas as transferências próprias do usuário.</param>
    /// <param name="empresasUsuario">Todas as empresas do usuário.</param>
    /// <exception cref="ArgumentException">
    /// Quando um beneficiário, uma transação, as transferências ou as empresas são de outro usuário.
    /// </exception>
    public static IReadOnlyList<PendenciaBeneficiario> ListarPendencias(
        IdUsuario idUsuario,
        IReadOnlyCollection<Beneficiario> beneficiariosDoUsuario,
        IEnumerable<Transacao> transacoes,
        TransferenciasProprias transferenciasProprias,
        EmpresasUsuario empresasUsuario)
    {
        beneficiariosDoUsuario.ConferirDono(idUsuario, nameof(beneficiariosDoUsuario));
        Transacao[] transacoesUsuario = transacoes.ToArray();
        transacoesUsuario.ConferirDono(idUsuario, nameof(transacoes));
        transferenciasProprias.ConferirDono(idUsuario, nameof(transferenciasProprias));
        empresasUsuario.ConferirDono(idUsuario, nameof(empresasUsuario));

        return transacoesUsuario
            .Where(t => ConferenciaSaidaService.PodePagarOuCobrarDespesa(t, transferenciasProprias, empresasUsuario))
            .Where(t => t.AliasTextoBeneficiario is Alias alias && beneficiariosDoUsuario.All(b => !b.PossuiAlias(alias)))
            .GroupBy(t => t.AliasTextoBeneficiario!)
            .Select(texto => new PendenciaBeneficiario(texto.Key, texto.Count(), texto.Max(t => t.Data)))
            .OrderByDescending(p => p.DataMaisRecente)
            .ToArray();
    }
}
