using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Tests.Shared.Despesas;

/// <summary>As despesas gravadas e sem recorrente vistas num mês, pela projeção do domínio, a única entrada.</summary>
public static class DespesasMesDeTeste
{
    extension(IdUsuario idUsuario)
    {
        /// <summary>As despesas do usuário no mês, sem nenhuma fatura paga.</summary>
        public DespesasMes MontarDespesasMes(MesReferencia mes, params Despesa[] despesas) =>
            idUsuario.MontarDespesasMes(mes, new PagamentosFaturas(idUsuario, pagamentos: []), despesas);

        /// <summary>As despesas do usuário no mês, com as faturas dos <paramref name="pagamentosFaturas"/> pagas.</summary>
        public DespesasMes MontarDespesasMes(MesReferencia mes, PagamentosFaturas pagamentosFaturas, params Despesa[] despesas)
        {
            return ProjecaoDespesasRecorrentesService.ProjetarMes(
                idUsuario,
                recorrentes: [],
                new CartoesUsuario(idUsuario, cartoes: []),
                despesas,
                importacoesFaturas: [],
                pagamentosFaturas,
                mes);
        }
    }

    extension(Despesa despesa)
    {
        /// <summary>A despesa no mês, sem nenhuma fatura paga.</summary>
        public DespesaMes ObterNoMes(MesReferencia mes) => despesa.IdUsuario.MontarDespesasMes(mes, despesa).Single();

        /// <summary>A despesa no mês, com as faturas dos <paramref name="pagamentosFaturas"/> pagas.</summary>
        public DespesaMes ObterNoMes(MesReferencia mes, PagamentosFaturas pagamentosFaturas) =>
            despesa.IdUsuario.MontarDespesasMes(mes, pagamentosFaturas, despesa).Single();
    }
}
