using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.Conciliacao;

/// <summary>
/// A visão da avaliação do agente: o mês como se o usuário não tivesse vinculado as despesas previstas. O resto do que
/// está gravado vale (o pagamento da fatura, as parcelas, a despesa lançada avulsa e o vínculo automático), porque a ordem
/// real do mês não fica registrada. A reabertura é só em memória, pelo <see cref="Despesa.ReabrirConciliacao"/>:
/// o servidor nesse modo não tem ferramenta que grave.
/// </summary>
public sealed class VisaoConciliacaoReaberta : IVisaoConciliacao
{
    /// <summary>Barrar o par que o usuário já desfez diria ao agente que ele está errado e inflaria a taxa de acerto.</summary>
    public bool IgnoraVinculosDesfeitos => true;

    public bool TransacaoAguardaVinculo(Transacao saida, IReadOnlyCollection<Despesa> despesasQueUsam) =>
        !despesasQueUsam.Any(despesa => despesa.UsaTransacaoForaConciliacao(saida.Id));

    public bool DespesaAguardaVinculo(Despesa despesa, MesReferencia mesReferencia) => despesa.AguardaVinculoReaberto(mesReferencia);

    /// <summary>
    /// Reabre a despesa, se a conciliação já a vinculou, e a despesa que usa a transação, se a usa pela conciliação. A
    /// despesa que a usa por outro caminho continua a usá-la.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// Quando a reabertura falha: a transação reaberta é sempre a <see cref="Despesa.TransacaoConciliada"/>, então a falha
    /// é bug, e não um caso que a prévia devolva ao modelo.
    /// </exception>
    public Maybe<Despesa> PrepararVinculo(Transacao transacao, Despesa despesa, Maybe<Despesa> despesaQueUsaATransacao)
    {
        if (despesa.FoiConciliada)
            Reabrir(despesa);

        Maybe<Despesa> outraDespesa = despesaQueUsaATransacao.Where(d => d.Id != despesa.Id);
        if (outraDespesa.HasValue && outraDespesa.Value.UsaTransacaoConciliada(transacao.Id))
            Reabrir(outraDespesa.Value);

        return despesaQueUsaATransacao
            .Map(d => d.Id == despesa.Id ? despesa : d)
            .Where(d => d.UsaTransacao(transacao.Id));
    }

    private static void Reabrir(Despesa despesa)
    {
        UnitResult<Erro> reaberta = despesa.ReabrirConciliacao();
        if (reaberta.IsFailure)
            throw new InvalidOperationException($"A reabertura da conciliação falhou: {reaberta.Error}");
    }
}
