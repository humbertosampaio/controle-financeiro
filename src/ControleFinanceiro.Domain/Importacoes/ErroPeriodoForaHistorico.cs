using ControleFinanceiro.Domain.Shared;

namespace ControleFinanceiro.Domain.Importacoes;

/// <summary>
/// O período escolhido para a sincronização não cabe no histórico do Open Finance, pela regra do
/// <see cref="JanelaSincronizacao.Criar"/>: termina depois de hoje ou começa antes do histórico.
/// </summary>
public sealed class ErroPeriodoForaHistorico : Erro
{
    public static readonly ErroPeriodoForaHistorico Instancia = new();

    internal ErroPeriodoForaHistorico()
        : base(
            "Importacoes.PeriodoForaHistorico",
            $"O período precisa terminar até hoje e caber nos {JanelaSincronizacao.MesesHistorico} meses de histórico do Open Finance.")
    {
    }
}
