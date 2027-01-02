using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Tests.Shared.Cartoes;

/// <summary>
/// Outro cartão do mesmo usuário, montado pela <see cref="CartoesUsuario"/> a partir de um cartão do fixture, trocando só
/// o que o teste escolhe.
/// </summary>
public static class CartoesDeTeste
{
    extension(Cartao cartao)
    {
        /// <summary>Os cartões do dono deste: ele e os <paramref name="outros"/>, na ordem.</summary>
        public CartoesUsuario MontarCartoesUsuario(params IEnumerable<Cartao> outros) => new(cartao.IdUsuario, [cartao, .. outros]);

        /// <summary>Outro final do mesmo banco, adicional, com o mesmo ciclo da fatura: sai na mesma fatura.</summary>
        public Cartao OutroFinal(SufixoCartao sufixo) => cartao.OutroFinal(sufixo, cartao.CicloFatura);

        /// <summary>Outro final do mesmo banco, adicional, com o <paramref name="ciclo"/>: com outro ciclo, sai em outra fatura.</summary>
        public Cartao OutroFinal(SufixoCartao sufixo, CicloFatura ciclo) => cartao.Copiar(cartao.Banco, sufixo, ciclo, PapelCartao.Adicional);

        /// <summary>A fatura do banco do cartão, com o vencimento e os lançamentos pedidos, todos no final dele, sem o total.</summary>
        public FaturaOpenFinance FaturaCom(VencimentoFatura vencimento, params LancamentoCartao[] lancamentos) =>
            cartao.FaturaComTotal(vencimento, total: null, lancamentos);

        /// <summary>
        /// A <see cref="CartoesDeTeste.FaturaCom(Cartao, VencimentoFatura, LancamentoCartao[])"/> com o total que o banco
        /// cobrou, que o caso escolhe à parte dos lançamentos.
        /// </summary>
        public FaturaOpenFinance FaturaComTotal(VencimentoFatura vencimento, Reais? total, params LancamentoCartao[] lancamentos)
        {
            return FaturaOpenFinance
                .Criar(
                    cartao.Banco,
                    vencimento,
                    fechamento: null,
                    total,
                    lancamentos.Select(lancamento => LancamentoFatura.Criar(lancamento, cartao.Sufixo)),
                    pagamentosAnteriores: [])
                .Value;
        }

        /// <summary>O mesmo final e o mesmo ciclo, num banco diferente do dele.</summary>
        public Cartao EmOutroBanco() => cartao.Copiar(Banco.List.First(b => b != cartao.Banco), cartao.Sufixo, cartao.CicloFatura, cartao.Papel);

        private Cartao Copiar(Banco banco, SufixoCartao sufixo, CicloFatura ciclo, PapelCartao papel)
        {
            return new CartoesUsuario(cartao.IdUsuario, cartoes: []).Criar(banco, sufixo, ciclo, papel).Value;
        }
    }
}
