using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.Cartoes;

namespace ControleFinanceiro.SaidaModelo.Tests.Tipos;

/// <summary>Monta a <see cref="DespesaMes"/> pela projeção do domínio, a única entrada.</summary>
internal static class DespesaMesExtensions
{
    extension(DespesaRecorrente recorrente)
    {
        /// <summary>A despesa que a recorrente sem cartão prevê para o mês.</summary>
        public DespesaMes Prever(MesReferencia mes)
        {
            return ProjecaoDespesasRecorrentesService
                .ProjetarMes(
                    recorrente.IdUsuario,
                    [recorrente],
                    new CartoesUsuario(recorrente.IdUsuario, cartoes: []),
                    gravadasMes: [],
                    importacoesFaturas: [],
                    new PagamentosFaturas(recorrente.IdUsuario, pagamentos: []),
                    mes)
                .Single();
        }

        /// <summary>A despesa que a recorrente no crédito do cartão prevê para o mês da fatura importada, sem compra ligada.</summary>
        /// <param name="gravadasMes">As despesas já gravadas no mês, nenhuma da recorrente.</param>
        public DespesaMes PreverAConferir(Cartao cartao, ImportacaoFatura importacao, params Despesa[] gravadasMes)
        {
            return ProjecaoDespesasRecorrentesService
                .ProjetarMes(
                    recorrente.IdUsuario,
                    [recorrente],
                    cartao.MontarCartoesUsuario(),
                    gravadasMes,
                    [importacao],
                    new PagamentosFaturas(recorrente.IdUsuario, pagamentos: []),
                    importacao.Vencimento.Mes)
                .Single(despesaMes => despesaMes is DespesaMesProjetada);
        }
    }
}
