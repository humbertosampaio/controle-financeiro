using ControleFinanceiro.Domain.Shared;

namespace ControleFinanceiro.Domain.Despesas;

/// <summary>
/// O vínculo da transação com a despesa já foi desfeito pelo usuário, e quem pediu o vínculo não disse que quer refazê-lo.
/// </summary>
public sealed class ErroVinculoDesfeito : Erro
{
    public static readonly ErroVinculoDesfeito Instancia = new();

    internal ErroVinculoDesfeito()
        : base("Despesas.VinculoDesfeito", "O vínculo da transação com a despesa já foi desfeito, e só se refaz a pedido do usuário.")
    {
    }
}
