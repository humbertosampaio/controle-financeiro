using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Tests.Shared;

/// <summary>
/// Outro cartão do mesmo usuário, montado pela <see cref="CartoesUsuario"/> a partir de um cartão do fixture, trocando só
/// o que o teste escolhe. Para outros dias, o teste chama o <see cref="Cartao.AlterarCicloFatura"/> no cartão devolvido.
/// </summary>
public static class CartoesDeTeste
{
    extension(Cartao cartao)
    {
        /// <summary>Os cartões do dono deste: ele e os <paramref name="outros"/>, na ordem.</summary>
        public CartoesUsuario MontarCartoesUsuario(params IEnumerable<Cartao> outros) => new(cartao.IdUsuario, [cartao, .. outros]);

        /// <summary>Outro final do mesmo banco, adicional, com o mesmo ciclo da fatura: sai na mesma fatura.</summary>
        public Cartao OutroFinal(SufixoCartao sufixo) => cartao.Copiar(cartao.Banco, sufixo, PapelCartao.Adicional);

        /// <summary>A fatura do banco do cartão, com o vencimento e os lançamentos pedidos, todos no final dele.</summary>
        public Fatura FaturaCom(VencimentoFatura vencimento, params LancamentoCartao[] lancamentos)
        {
            return Fatura
                .Criar(
                    cartao.Banco,
                    vencimento,
                    lancamentos.Select(lancamento => LancamentoFatura.Criar(lancamento, cartao.Sufixo)),
                    pagamentosAnteriores: [])
                .Value;
        }

        /// <summary>O mesmo final e o mesmo ciclo, num banco diferente do dele.</summary>
        public Cartao EmOutroBanco() => cartao.Copiar(Banco.List.First(b => b != cartao.Banco), cartao.Sufixo, cartao.Papel);

        private Cartao Copiar(Banco banco, SufixoCartao sufixo, PapelCartao papel)
        {
            return new CartoesUsuario(cartao.IdUsuario, cartoes: []).Criar(banco, sufixo, cartao.CicloFatura, papel).Value;
        }
    }
}
