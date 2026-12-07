using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Diz se o único elo entre a transação e o beneficiário da despesa é o documento mascarado, para a avaliação do agente
/// medir o efeito da máscara. Ter documento não basta: a descrição e a contraparte sem ele também não podem trazer o nome nem um
/// alias do beneficiário.
/// </summary>
public static class EloDocumentoService
{
    /// <exception cref="ArgumentException">Quando a transação é de outro usuário: é bug de quem chama.</exception>
    public static bool IdentificaBeneficiarioApenasPeloDocumento(Transacao transacao, Beneficiario beneficiario)
    {
        transacao.ConferirDono(beneficiario.IdUsuario, nameof(transacao));

        if (!transacao.TemDocumento)
            return false;

        TextoNormalizado descricaoEContraparte = transacao.DescricaoEContraparteSemDocumentos;
        return !beneficiario.NomesSemDocumentos().Any(descricaoEContraparte.Contem);
    }
}
