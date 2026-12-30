using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.Conciliacao;

/// <summary>A visão da conciliação de verdade: o que está gravado.</summary>
public sealed class VisaoConciliacaoAtual : IVisaoConciliacao
{
    public bool IgnoraVinculosDesfeitos => false;

    public bool TransacaoAguardaVinculo(Transacao saida, IReadOnlyCollection<Despesa> despesasQueUsam) =>
        !despesasQueUsam.Any(despesa => despesa.UsaTransacao(saida.Id));

    public bool DespesaAguardaVinculo(Despesa despesa, MesReferencia mesReferencia) => despesa.AguardaVinculo(mesReferencia);

    public bool DespesaEstaAConferir(DespesaMes despesaMes) => despesaMes.Situacao == SituacaoDespesaMes.AConferir;

    /// <summary>Nada muda: a despesa que usa a transação é a gravada.</summary>
    public Maybe<Despesa> PrepararVinculo(Transacao transacao, Despesa despesa, Maybe<Despesa> despesaQueUsaATransacao) => despesaQueUsaATransacao;
}
