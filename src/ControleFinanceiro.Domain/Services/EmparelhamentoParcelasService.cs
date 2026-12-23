using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Decide qual transação paga qual parcela dentro de uma mesma <see cref="ParcelaDaCompra"/>. A chave não inclui o valor:
/// sem a rodada por valor igual, gêmeas de valores diferentes poderiam trocar de despesa entre meses e registrar o efetivo
/// errado. O que sobra casa na ordem de valor. O desempate pelo id torna o resultado independente da ordem das listas. O
/// vínculo desfeito não se refaz: a transação procura outra vaga e, sem nenhuma que a aceite, fica sem parcela.
/// </summary>
internal static class EmparelhamentoParcelasService
{
    public static IReadOnlyList<Vinculo> Emparelhar(IEnumerable<TransacaoCartao> transacoes, IEnumerable<Vaga> vagas)
    {
        List<Vaga> vagasLivres = vagas
            .OrderBy(v => v.ValorProjetado)
            .ThenBy(v => v.Despesa)
            .ToList();
        List<TransacaoCartao> semValorIgual = [];
        List<Vinculo> vinculos = [];

        foreach (TransacaoCartao transacao in transacoes.OrderBy(t => t.ValorAbsoluto).ThenBy(t => t))
        {
            ReaisPositivo valor = transacao.ValorAbsoluto;
            if (vagasLivres.Find(v => v.ValorProjetado == valor && v.Aceita(transacao)) is Vaga vaga)
                Ocupar(vaga, transacao);
            else
                semValorIgual.Add(transacao);
        }

        foreach (TransacaoCartao transacao in semValorIgual)
        {
            if (vagasLivres.Find(v => v.Aceita(transacao)) is Vaga vaga)
                Ocupar(vaga, transacao);
        }

        return vinculos;

        void Ocupar(Vaga vaga, TransacaoCartao transacao)
        {
            vagasLivres.Remove(vaga);
            vinculos.Add(new Vinculo(transacao, vaga.Despesa));
        }
    }

    public sealed record Vaga(DespesaParcelada Despesa, ParcelaDespesa Parcela)
    {
        public ReaisPositivo ValorProjetado => Parcela.ValorProjetado;

        /// <summary>Falso quando o vínculo da transação com a despesa foi desfeito.</summary>
        public bool Aceita(TransacaoCartao transacao) => !Despesa.VinculoFoiDesfeito(transacao.Id);
    }

    public sealed record Vinculo(TransacaoCartao Transacao, DespesaParcelada Despesa);
}
