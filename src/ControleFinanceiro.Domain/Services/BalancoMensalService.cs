using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.Extensions;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Calcula o balanço de um mês a partir da renda líquida atual do usuário e dos pagamentos das despesas que caem
/// nele, pelo valor vigente de cada um. A despesa do cartão cobrada entra pelo valor cobrado, no pago quando o
/// pagamento da fatura a cobre e no pendente enquanto não, e a estornada e a parcela cancelada ficam fora dos dois
/// totais. A renda não tem histórico: um mês passado usa a de hoje, e entradas fora do salário não contam.
/// </summary>
public static class BalancoMensalService
{
    /// <param name="despesasMes">Todas as despesas do usuário no mês: só as que contam no balanço são somadas.</param>
    /// <exception cref="ArgumentException">Quando uma das despesas é de outro usuário: é bug de quem chama.</exception>
    public static BalancoMensal Calcular(Usuario usuario, DespesasMes despesasMes)
    {
        despesasMes.Select(d => d.Despesa).ToArray().ConferirDono(usuario.Id, nameof(despesasMes));

        IReadOnlyList<DespesaMes> despesasBalanco = despesasMes.ListarDoBalanco();

        return new BalancoMensal(
            despesasMes.Mes,
            usuario.RendaLiquida,
            totalPago: despesasBalanco.Where(d => d.Pagamento.EstaPago).Sum(d => d.ValorVigente),
            totalPendente: despesasBalanco.Where(d => d.Pagamento.EstaPendente).Sum(d => d.ValorVigente));
    }
}
