using ControleFinanceiro.Domain.Shared;

namespace ControleFinanceiro.Domain.Despesas;

/// <summary>
/// A despesa não tem ligação vigente com uma recorrente para desfazer: a que nasceu da recorrente já é dela, a avulsa não é de
/// nenhuma e a que teve a ligação desfeita já não tem o que desfazer.
/// </summary>
public sealed class ErroDespesaNaoLigadaRecorrente : Erro
{
    public static readonly ErroDespesaNaoLigadaRecorrente Instancia = new();

    internal ErroDespesaNaoLigadaRecorrente()
        : base("Despesas.NaoLigadaRecorrente", "A despesa não foi ligada a uma despesa recorrente depois de criada.")
    {
    }
}
