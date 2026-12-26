using ControleFinanceiro.Domain.Shared;

namespace ControleFinanceiro.Domain.Despesas;

/// <summary>
/// A transação e a despesa não formam um par único no mês: outra saída livre identifica o mesmo beneficiário, ou outra
/// despesa dele está pendente. Escolher entre elas cabe ao usuário.
/// </summary>
public sealed class ErroVinculoAmbiguo : Erro
{
    public static readonly ErroVinculoAmbiguo Instancia = new();

    internal ErroVinculoAmbiguo()
        : base("Despesas.VinculoAmbiguo", "Outra saída ou outra despesa do mesmo beneficiário disputa o vínculo no mês.")
    {
    }
}
