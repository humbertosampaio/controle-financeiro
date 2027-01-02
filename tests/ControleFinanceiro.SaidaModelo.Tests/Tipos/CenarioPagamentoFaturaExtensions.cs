using ControleFinanceiro.Application.Despesas;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared.Cartoes;
using ControleFinanceiro.Tests.Shared.PagamentosFatura;
using ControleFinanceiro.Tests.Shared.Transacoes;

namespace ControleFinanceiro.SaidaModelo.Tests.Tipos;

/// <summary>O candidato que os testes de payload serializam, montado pelo serviço de domínio.</summary>
internal static class CenarioPagamentoFaturaExtensions
{
    extension(CenarioPagamentoFatura cenario)
    {
        /// <summary>A fatura de 100,00 do cartão e a saída de 100,00 no dia do vencimento: o candidato único.</summary>
        public CandidatoPagamentoFaturaDto CandidatoPagamentoFaturaUnico(Cartao cartao, VencimentoFatura vencimento, LancamentoConta compra, LancamentoConta linhaSaida)
        {
            cenario.ImportarFatura(cartao, vencimento, compra.NoCartaoComValor(-100m));
            TransacaoConta saida = cenario.Saida(linhaSaida, vencimento, (ReaisNaoNegativo)100m);
            CandidatoPagamentoFatura candidato = cenario.Apontar(cartao.MontarCartoesUsuario(), vencimento.Mes).Single();

            return new CandidatoPagamentoFaturaDto(candidato, saida);
        }
    }
}
