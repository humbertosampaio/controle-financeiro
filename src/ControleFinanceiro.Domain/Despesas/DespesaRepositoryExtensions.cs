using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Domain.Despesas;

public static class DespesaRepositoryExtensions
{
    extension(IDespesaRepository despesas)
    {
        /// <summary>
        /// A despesa que já usa a transação, pela origem dela: a compra do cartão é usada pela despesa que cobrou, e a saída da
        /// conta, pela simples que pagou. É a mesma regra do <see cref="Services.VinculoTransacaoService.DesfazerVinculo"/>.
        /// </summary>
        /// <exception cref="InvalidOperationException">Quando o tipo da transação não tem regra.</exception>
        public async Task<Maybe<Despesa>> ObterQueUsaAsync(Transacao transacao, CancellationToken cancellationToken)
        {
            return transacao switch
            {
                TransacaoConta saidaConta => (await despesas.ObterPeloPagamentoAsync(saidaConta.Id, cancellationToken)).Map(Despesa (simples) => simples),
                TransacaoCartao compra => await despesas.ObterPelaCobrancaAsync(compra.Id, cancellationToken),
                _ => throw Services.VinculoTransacaoService.TransacaoSemRegra(transacao),
            };
        }

        /// <summary>
        /// As despesas que já usam alguma das transações, pela origem de cada uma, pela mesma regra do
        /// <see cref="ObterQueUsaAsync"/>: as compras do cartão, pelas despesas que cobraram, e as saídas da conta, pelas que
        /// pagaram.
        /// </summary>
        /// <exception cref="InvalidOperationException">Quando o tipo de uma transação não tem regra.</exception>
        public async Task<IReadOnlyList<Despesa>> ListarQueUsamAsync(IReadOnlyCollection<Transacao> transacoes, CancellationToken cancellationToken)
        {
            List<IdTransacao> saidasConta = [];
            List<IdTransacao> compras = [];
            foreach (Transacao transacao in transacoes)
            {
                List<IdTransacao> ids = transacao switch
                {
                    TransacaoConta => saidasConta,
                    TransacaoCartao => compras,
                    _ => throw Services.VinculoTransacaoService.TransacaoSemRegra(transacao),
                };
                ids.Add(transacao.Id);
            }

            IReadOnlyList<Despesa> pagas = await despesas.ListarPagasPorAsync(saidasConta, cancellationToken);
            IReadOnlyList<Despesa> cobradas = await despesas.ListarCobradasPorAsync(compras, cancellationToken);

            return pagas.UnionBy(cobradas, despesa => despesa.Id).ToArray();
        }
    }
}
