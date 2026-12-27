using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Marca a entrada como devolução de aporte, na empresa que o <see cref="ReconhecimentoEmpresaService"/> reconhece nela, e a
/// desmarca.
/// </summary>
public static class DevolucaoAporteService
{
    /// <summary>
    /// Marca a entrada na empresa de onde ela veio; repetir não muda nada. Falha com
    /// <see cref="ErroTransacaoNaoEhEntradaEmpresa"/>.
    /// </summary>
    /// <exception cref="ArgumentException">Quando as empresas são de outro usuário: é bug de quem chama.</exception>
    public static UnitResult<Erro> Registrar(EmpresasUsuario empresasUsuario, Transacao transacao)
    {
        return ReconhecimentoEmpresaService
            .Reconhecer(transacao, empresasUsuario)
            .Where(_ => transacao.EhEntrada)
            .ToResult<Empresa, Erro>(ErroTransacaoNaoEhEntradaEmpresa.Instancia)
            .Tap(empresa => empresa.RegistrarDevolucaoAporte(transacao.Id));
    }

    /// <summary>
    /// Desmarca a entrada, que volta a ser renda; sem marca, não muda nada. Tira a marca de toda empresa que a tem, e não só da
    /// reconhecida: uma mudança nos aliases ou no CNPJ pode ter passado a entrada para outra empresa depois de marcada.
    /// </summary>
    /// <exception cref="ArgumentException">Quando as empresas são de outro usuário: é bug de quem chama.</exception>
    public static void Desfazer(EmpresasUsuario empresasUsuario, Transacao transacao)
    {
        empresasUsuario.ConferirDono(transacao.IdUsuario, nameof(empresasUsuario));

        foreach (Empresa empresa in empresasUsuario)
            empresa.DesfazerDevolucaoAporte(transacao.Id);
    }
}
