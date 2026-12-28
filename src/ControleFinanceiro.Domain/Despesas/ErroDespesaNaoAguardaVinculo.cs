using ControleFinanceiro.Domain.Shared;

namespace ControleFinanceiro.Domain.Despesas;

/// <summary>
/// A despesa não aguarda vínculo no mês em que a transação a pagaria ou cobraria: é de outro mês, já está paga ou já foi
/// cobrada. Vincular as duas mesmo assim cabe ao usuário.
/// </summary>
public sealed class ErroDespesaNaoAguardaVinculo : Erro
{
    public static readonly ErroDespesaNaoAguardaVinculo Instancia = new();

    internal ErroDespesaNaoAguardaVinculo()
        : base("Despesas.NaoAguardaVinculo", "A despesa não aguarda vínculo no mês da transação.")
    {
    }
}
