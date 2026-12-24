using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// As compras do cartão de um beneficiário, de um alias só ou de todos, conferidas. Serve às duas factories que criam as
/// despesas que esperavam um alias.
/// </summary>
internal static class ComprasBeneficiarioService
{
    /// <param name="importacoesFatura">As importações de fatura do usuário, entre elas a de cada compra.</param>
    /// <param name="saidasAlias">As saídas do cartão com o texto do alias; as de outro texto são ignoradas.</param>
    /// <returns>As saídas com o texto do alias.</returns>
    /// <exception cref="ArgumentException">
    /// Quando o beneficiário, uma importação ou uma compra é de outro usuário, quando o beneficiário não tem o alias, ou
    /// quando a importação de uma compra não está na lista.
    /// </exception>
    public static TransacaoCartao[] ObterConferidas(
        IdUsuario idUsuario,
        Beneficiario beneficiario,
        Alias alias,
        IReadOnlyCollection<ImportacaoFatura> importacoesFatura,
        IEnumerable<TransacaoCartao> saidasAlias)
    {
        if (!beneficiario.PossuiAlias(alias))
            throw new ArgumentException("O beneficiário não tem o alias.", nameof(alias));

        return ObterConferidas(idUsuario, beneficiario, importacoesFatura, saidasAlias.Where(t => t.AliasTextoBeneficiario == alias));
    }

    /// <param name="importacoesFatura">As importações de fatura do usuário, entre elas a de cada compra.</param>
    /// <param name="transacoes">As transações do cartão; as sem alias do beneficiário são ignoradas.</param>
    /// <returns>As saídas com o texto de algum alias do beneficiário.</returns>
    /// <exception cref="ArgumentException">
    /// Quando o beneficiário, uma importação ou uma compra é de outro usuário, ou quando a importação de uma compra não está
    /// na lista.
    /// </exception>
    public static TransacaoCartao[] ObterConferidas(
        IdUsuario idUsuario,
        Beneficiario beneficiario,
        IReadOnlyCollection<ImportacaoFatura> importacoesFatura,
        IEnumerable<TransacaoCartao> transacoes)
    {
        beneficiario.ConferirDono(idUsuario, nameof(beneficiario));
        importacoesFatura.ConferirDono(idUsuario, nameof(importacoesFatura));

        TransacaoCartao[] compras = transacoes
            .Where(t => t.AliasTextoBeneficiario is Alias alias && beneficiario.PossuiAlias(alias))
            .ToArray();
        compras.ConferirDono(idUsuario, nameof(transacoes));
        if (compras.Any(t => !importacoesFatura.Any(i => i.Id == t.IdImportacao)))
            throw new ArgumentException("A importação de uma compra não está na lista.", nameof(importacoesFatura));

        return compras;
    }
}
