using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Os textos de beneficiário das saídas já gravadas que ainda não são alias de nenhum beneficiário do usuário e esperam que
/// ele os resolva.
/// </summary>
public static class PendenciasBeneficiarioService
{
    /// <summary>
    /// A fila dos textos sem alias nas transações já gravadas, das duas origens: um item por texto, com quantas saídas o
    /// trazem e a data da mais recente, da pendência mais recente à mais antiga. Fica de fora a saída que não foi para um
    /// terceiro (<see cref="ConferenciaSaidaService.ConferirSaidaParaTerceiro"/>): numa transferência própria, quem a recebeu
    /// foi o próprio usuário, e no aporte, uma empresa dele. A que já pagou uma despesa ou uma fatura continua na fila.
    /// </summary>
    /// <param name="beneficiariosUsuario">Todos os beneficiários do usuário.</param>
    /// <param name="transacoes">As transações do usuário; a entrada e o texto que já é alias ficam de fora.</param>
    /// <param name="transferenciasProprias">Todas as transferências próprias do usuário.</param>
    /// <param name="empresasUsuario">Todas as empresas do usuário.</param>
    /// <exception cref="ArgumentException">
    /// Quando uma transação, os beneficiários, as transferências ou as empresas são de outro usuário.
    /// </exception>
    public static IReadOnlyList<PendenciaBeneficiario> Listar(
        IdUsuario idUsuario,
        BeneficiariosUsuario beneficiariosUsuario,
        IEnumerable<Transacao> transacoes,
        TransferenciasProprias transferenciasProprias,
        EmpresasUsuario empresasUsuario)
    {
        beneficiariosUsuario.ConferirDono(idUsuario, nameof(beneficiariosUsuario));
        Transacao[] transacoesUsuario = transacoes.ToArray();
        transacoesUsuario.ConferirDono(idUsuario, nameof(transacoes));
        transferenciasProprias.ConferirDono(idUsuario, nameof(transferenciasProprias));
        empresasUsuario.ConferirDono(idUsuario, nameof(empresasUsuario));

        return transacoesUsuario
            .Where(t => ConferenciaSaidaService.ConferirSaidaParaTerceiro(t, transferenciasProprias, empresasUsuario).IsSuccess)
            .Where(t => t.AliasTextoBeneficiario is Alias alias && !beneficiariosUsuario.PossuiAlias(alias))
            .GroupBy(t => t.AliasTextoBeneficiario!)
            .Select(texto => new PendenciaBeneficiario(texto.Key, texto.Count(), texto.Max(t => t.Data)))
            .OrderByDescending(p => p.DataMaisRecente)
            .ToArray();
    }
}
