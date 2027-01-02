using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Shared.Extensions;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Calcula o balanço de um mês a partir do que entrou nas contas do usuário, pela data no extrato, e dos pagamentos das
/// despesas que caem nele, pelo valor vigente de cada um. A despesa do cartão cobrada entra pelo valor cobrado, no pago
/// quando o pagamento da fatura a cobre e no pendente enquanto não, e a estornada e a parcela cancelada ficam fora dos dois
/// totais. A entrada na fatura do cartão não conta: o estorno já tira a despesa dos totais. A receita que falta entrar é
/// prevista pelo <see cref="PrevisaoReceitaService"/>.
/// </summary>
public static class BalancoMensalService
{
    /// <param name="despesasMes">Todas as despesas do usuário no mês: só as que contam no balanço são somadas.</param>
    /// <param name="mesCorrente">O mês de hoje, de que saem os meses de referência.</param>
    /// <param name="transacoesContaMes">As transações de todas as contas do usuário no mês, entradas e saídas.</param>
    /// <param name="transacoesContaMesesReferencia">
    /// As transações de todas as contas nos meses do <see cref="PrevisaoReceitaService.ListarMesesReferencia"/>. O mês sem
    /// nenhuma não tem extrato, e fica fora da previsão. Vazia, não há previsão.
    /// </param>
    /// <param name="transferencias">Todas as transferências do usuário, vigentes e desfeitas.</param>
    /// <exception cref="ArgumentException">
    /// Quando um dos argumentos é de outro usuário, uma transação do mês é de outro ou uma de referência não é de um dos
    /// meses de referência: é bug de quem chama.
    /// </exception>
    public static BalancoMensal Calcular(
        DespesasMes despesasMes,
        MesReferencia mesCorrente,
        IReadOnlyCollection<TransacaoConta> transacoesContaMes,
        IReadOnlyCollection<TransacaoConta> transacoesContaMesesReferencia,
        TransferenciasProprias transferencias,
        EmpresasUsuario empresasUsuario)
    {
        despesasMes.Select(d => d.Despesa).ToArray().ConferirDono(empresasUsuario.IdUsuario, nameof(despesasMes));
        transacoesContaMes.ConferirDono(empresasUsuario.IdUsuario, nameof(transacoesContaMes));
        transacoesContaMesesReferencia.ConferirDono(empresasUsuario.IdUsuario, nameof(transacoesContaMesesReferencia));
        transferencias.ConferirDono(empresasUsuario.IdUsuario, nameof(transferencias));

        if (transacoesContaMes.Any(t => !despesasMes.Mes.Contem(t.Data)))
            throw new ArgumentException("A lista traz uma transação de outro mês.", nameof(transacoesContaMes));

        IReadOnlyList<MesReferencia> mesesReferencia = PrevisaoReceitaService.ListarMesesReferencia(despesasMes.Mes, mesCorrente);
        if (transacoesContaMesesReferencia.Any(t => !mesesReferencia.Contains(t.Data)))
            throw new ArgumentException("A lista traz uma transação que não é de um mês de referência.", nameof(transacoesContaMesesReferencia));

        ComposicaoEntradas entradas = ComporEntradas(transacoesContaMes, transferencias, empresasUsuario);
        ComposicaoEntradas[] entradasMesesReferencia = transacoesContaMesesReferencia
            .GroupBy(t => (MesReferencia)t.Data)
            .Select(transacoesMes => ComporEntradas(transacoesMes, transferencias, empresasUsuario))
            .ToArray();

        IReadOnlyList<DespesaMes> despesasBalanco = despesasMes.ListarDoBalanco();

        return new BalancoMensal(
            despesasMes.Mes,
            entradas,
            PrevisaoReceitaService.CalcularReceitaAReceber(entradas, entradasMesesReferencia),
            totalPago: despesasBalanco.Where(d => d.Pagamento.EstaPago).Sum(d => d.ValorVigente),
            totalPendente: despesasBalanco.Where(d => d.Pagamento.EstaPendente).Sum(d => d.ValorVigente));
    }

    private static ComposicaoEntradas ComporEntradas(
        IEnumerable<TransacaoConta> transacoesConta,
        TransferenciasProprias transferencias,
        EmpresasUsuario empresasUsuario)
    {
        ILookup<TipoEntrada, TransacaoConta> entradasPorTipo = transacoesConta
            .Where(t => t.EhEntrada)
            .ToLookup(t => ClassificacaoEntradaService.Classificar(t, transferencias, empresasUsuario));

        return new ComposicaoEntradas(
            rendaEmpresas: entradasPorTipo[TipoEntrada.RendaEmpresa].Sum(t => t.ValorAbsoluto),
            rendimentos: entradasPorTipo[TipoEntrada.Rendimento].Sum(t => t.ValorAbsoluto),
            terceiros: entradasPorTipo[TipoEntrada.Terceiro].Sum(t => t.ValorAbsoluto),
            contasProprias: entradasPorTipo[TipoEntrada.ContaPropria].Sum(t => t.ValorAbsoluto),
            devolucoesAporte: entradasPorTipo[TipoEntrada.DevolucaoAporte].Sum(t => t.ValorAbsoluto),
            capitalInvestimento: entradasPorTipo[TipoEntrada.CapitalInvestimento].Sum(t => t.ValorAbsoluto));
    }
}
