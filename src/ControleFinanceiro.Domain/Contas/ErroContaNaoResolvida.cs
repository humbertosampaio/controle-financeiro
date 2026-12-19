using ControleFinanceiro.Domain.Shared;

namespace ControleFinanceiro.Domain.Contas;

/// <summary>
/// O usuário não tem a conta de onde veio o extrato. Não leva a conta: a tela refaz a prévia para saber qual é.
/// </summary>
public sealed class ErroContaNaoResolvida : Erro
{
    public static readonly ErroContaNaoResolvida Instancia = new();

    internal ErroContaNaoResolvida()
        : base(
            "Contas.NaoResolvida",
            "A conta do extrato não está cadastrada; refaça a prévia e cadastre-a antes de importar.")
    {
    }
}
