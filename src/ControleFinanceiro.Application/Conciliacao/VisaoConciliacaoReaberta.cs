using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.Conciliacao;

/// <summary>
/// A visão da avaliação do agente: o mês como se a conciliação da despesa prevista não tivesse acontecido. O resto do que
/// está gravado vale (o pagamento da fatura, as parcelas e a despesa lançada avulsa), porque a ordem real do mês não fica
/// registrada. A reabertura é só em memória, pelo <see cref="ReaberturaConciliacaoService"/>: o servidor nesse modo não
/// tem ferramenta que grave.
/// </summary>
public sealed class VisaoConciliacaoReaberta : IVisaoConciliacao
{
    private readonly ITransacaoRepository _transacoes;

    public VisaoConciliacaoReaberta(ITransacaoRepository transacoes)
    {
        _transacoes = transacoes;
    }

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
    public async Task<Maybe<Despesa>> PrepararVinculoAsync(
        Transacao transacao,
        Despesa despesa,
        Maybe<Despesa> despesaQueUsaATransacao,
        CancellationToken cancellationToken)
    {
        await ReabrirAsync(despesa, transacao, cancellationToken);

        Maybe<Despesa> outraDespesa = despesaQueUsaATransacao.Where(d => d.Id != despesa.Id);
        if (outraDespesa.HasValue && outraDespesa.Value.UsaTransacaoConciliada(transacao.Id))
            Reabrir(outraDespesa.Value, transacao);

        return despesaQueUsaATransacao
            .Map(d => d.Id == despesa.Id ? despesa : d)
            .Where(d => d.UsaTransacao(transacao.Id));
    }

    /// <param name="transacao">A transação do vínculo pedido, que pode ser a que a conciliação já ligou à despesa.</param>
    private async Task ReabrirAsync(Despesa despesa, Transacao transacao, CancellationToken cancellationToken)
    {
        if (!despesa.FoiConciliada)
            return;

        IdTransacao idTransacaoConciliada = despesa.TransacaoConciliada.Value;

        Transacao transacaoConciliada = idTransacaoConciliada == transacao.Id
            ? transacao
            : (await _transacoes.ObterAsync(idTransacaoConciliada, cancellationToken)).Value;

        Reabrir(despesa, transacaoConciliada);
    }

    private static void Reabrir(Despesa despesa, Transacao transacaoConciliada)
    {
        UnitResult<Erro> reaberta = ReaberturaConciliacaoService.Reabrir(despesa, transacaoConciliada);
        if (reaberta.IsFailure)
            throw new InvalidOperationException($"A reabertura da conciliação falhou com {reaberta.Error.GetType().Name}.");
    }
}
