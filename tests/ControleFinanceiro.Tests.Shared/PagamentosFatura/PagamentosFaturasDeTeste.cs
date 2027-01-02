using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared.Cartoes;

namespace ControleFinanceiro.Tests.Shared.PagamentosFatura;

/// <summary>Os pagamentos de fatura de um usuário, montados pela <see cref="PagamentosFaturas"/> a partir de um cartão dele.</summary>
public static class PagamentosFaturasDeTeste
{
    extension(Cartao cartao)
    {
        /// <summary>Os pagamentos do dono do cartão, com um só: o da fatura dele que vence no mês, paga pela saída.</summary>
        public PagamentosFaturas MontarPagamentosFaturas(MesReferencia mesVencimento, IdTransacao idSaida, DateOnly dataPagamento)
        {
            PagamentosFaturas pagamentos = new(cartao.IdUsuario, pagamentos: []);
            FaturaCartao fatura = FaturaCartao.DoCartao(cartao.Id, cartao.MontarCartoesUsuario(), mesVencimento);
            _ = pagamentos.Registrar(idSaida, dataPagamento, fatura).Value;

            return pagamentos;
        }

        /// <summary>Como o outro, por uma saída qualquer, para quando só importa a fatura estar paga.</summary>
        public PagamentosFaturas MontarPagamentosFaturas(MesReferencia mesVencimento) =>
            cartao.MontarPagamentosFaturas(mesVencimento, IdTransacao.FromNewVersion7Guid(), mesVencimento.Inicio);
    }
}
