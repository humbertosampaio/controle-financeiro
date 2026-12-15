using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// As compras do cartão de um texto que acabou de virar alias de um beneficiário, conferidas. Serve às duas factories
/// que criam as despesas que esperavam o alias.
/// </summary>
internal static class ComprasAliasService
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
        beneficiario.ConferirDono(idUsuario, nameof(beneficiario));
        importacoesFatura.ConferirDono(idUsuario, nameof(importacoesFatura));

        if (!beneficiario.PossuiAlias(alias))
            throw new ArgumentException("O beneficiário não tem o alias.", nameof(alias));

        TransacaoCartao[] compras = saidasAlias.Where(t => t.AliasTextoBeneficiario == alias).ToArray();
        compras.ConferirDono(idUsuario, nameof(saidasAlias));
        if (compras.Any(t => !importacoesFatura.Any(i => i.Id == t.IdImportacao)))
            throw new ArgumentException("A importação de uma compra não está na lista.", nameof(importacoesFatura));

        return compras;
    }
}
