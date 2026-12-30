using ControleFinanceiro.Domain.Shared;

namespace ControleFinanceiro.Domain.Importacoes;

/// <summary>
/// O período escolhido para a sincronização termina depois de hoje, pela regra do
/// <see cref="JanelaSincronizacao.Criar"/>.
/// </summary>
public sealed class ErroPeriodoFuturo : Erro
{
    public static readonly ErroPeriodoFuturo Instancia = new();

    internal ErroPeriodoFuturo()
        : base("Importacoes.PeriodoFuturo", "O período precisa terminar até hoje.")
    {
    }
}
