using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Decide qual transação paga qual parcela dentro de uma mesma <see cref="ParcelaDaCompra"/>. A chave não inclui o valor:
/// sem a rodada por valor igual, gêmeas de valores diferentes poderiam trocar de despesa entre meses e registrar o efetivo
/// errado. Antes dela, a de valor e texto iguais evita a mesma troca entre gêmeas de mesmo valor e textos diferentes. O que
/// sobra casa na ordem de valor. O desempate pelo id torna o resultado independente da ordem das listas. O vínculo desfeito
/// não se refaz: a transação procura outra vaga e, sem nenhuma que a aceite, fica sem parcela.
/// </summary>
internal static class EmparelhamentoParcelasService
{
    public static IReadOnlyList<Vinculo> Emparelhar(IEnumerable<TransacaoCartao> transacoes, IEnumerable<Vaga> vagas)
    {
        List<Vaga> vagasLivres = vagas
            .OrderBy(v => v.ValorProjetado)
            .ThenBy(v => v.Despesa)
            .ToList();
        List<TransacaoCartao> transacoesLivres = transacoes
            .OrderBy(t => t.ValorAbsoluto)
            .ThenBy(t => t)
            .ToList();
        List<Vinculo> vinculos = [];

        OcuparVagas((vaga, transacao) => vaga.TemMesmoValor(transacao) && vaga.Despesa.TemTextoCompra(transacao));
        OcuparVagas((vaga, transacao) => vaga.TemMesmoValor(transacao));
        OcuparVagas((_, _) => true);

        return vinculos;

        void OcuparVagas(Func<Vaga, TransacaoCartao, bool> casa)
        {
            foreach (TransacaoCartao transacao in transacoesLivres.ToArray())
            {
                if (vagasLivres.Find(v => v.Aceita(transacao) && casa(v, transacao)) is not Vaga vaga)
                    continue;

                vagasLivres.Remove(vaga);
                transacoesLivres.Remove(transacao);
                vinculos.Add(new Vinculo(transacao, vaga.Despesa));
            }
        }
    }

    public sealed record Vaga(DespesaParcelada Despesa, ParcelaDespesa Parcela)
    {
        public ReaisNaoNegativo ValorProjetado => Parcela.ValorProjetado;

        public bool TemMesmoValor(TransacaoCartao transacao) => Despesa.ProjetaValorCompra(transacao, Parcela.NumeroParcela);

        /// <summary>Falso quando o vínculo da transação com a despesa foi desfeito.</summary>
        public bool Aceita(TransacaoCartao transacao) => !Despesa.VinculoFoiDesfeito(transacao.Id);
    }

    public sealed record Vinculo(TransacaoCartao Transacao, DespesaParcelada Despesa);
}
