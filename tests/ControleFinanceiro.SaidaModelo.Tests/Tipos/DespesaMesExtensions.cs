using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared;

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
                    importacao.Vencimento.Mes)
                .Single(despesaMes => despesaMes is DespesaMesProjetada);
        }
    }
}
