using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Diz o que uma entrada da conta representa para o usuário, nesta ordem: a transferência própria vigente, que é um fato
/// gravado, a empresa dele, o investimento, o próprio titular do outro lado e, sem nenhum deles, um terceiro.
/// </summary>
public static class ClassificacaoEntradaService
{
    /// <param name="transferencias">Todas as transferências do usuário, vigentes e desfeitas.</param>
    /// <exception cref="ArgumentException">
    /// Quando a transação não é entrada ou uma das coleções é de outro usuário: é bug de quem chama.
    /// </exception>
    public static TipoEntrada Classificar(
        TransacaoConta transacao,
        TransferenciasProprias transferencias,
        EmpresasUsuario empresasUsuario)
    {
        transferencias.ConferirDono(transacao.IdUsuario, nameof(transferencias));
        empresasUsuario.ConferirDono(transacao.IdUsuario, nameof(empresasUsuario));

        if (!transacao.EhEntrada)
            throw new ArgumentException("A transação não é uma entrada.", nameof(transacao));

        if (transferencias.UsaTransacao(transacao.Id))
            return TipoEntrada.ContaPropria;

        Maybe<Empresa> empresa = ReconhecimentoEmpresaService.Reconhecer(transacao, empresasUsuario);
        if (empresa.HasValue)
            return empresa.Value.EhDevolucaoAporte(transacao.Id) ? TipoEntrada.DevolucaoAporte : TipoEntrada.RendaEmpresa;

        return transacao.ObterTipoEntradaInformado();
    }
}
