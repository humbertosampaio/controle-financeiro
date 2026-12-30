using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.Conciliacao;

/// <summary>
/// O que conta como já vinculado nas leituras da conciliação e na prévia do vínculo: o estado gravado, na conciliação de
/// verdade, ou o mês como se o usuário não tivesse vinculado as despesas previstas, na avaliação do agente.
/// </summary>
public interface IVisaoConciliacao
{
    /// <summary>Se a prévia aceita o vínculo que o usuário já desfez, mesmo sem ele pedir para refazê-lo.</summary>
    bool IgnoraVinculosDesfeitos { get; }

    /// <summary>Se a saída ainda espera o vínculo com uma despesa, dadas as despesas que já a usam.</summary>
    bool TransacaoAguardaVinculo(Transacao saida, IReadOnlyCollection<Despesa> despesasQueUsam);

    /// <summary>Se a despesa espera, no mês, o vínculo com a transação do extrato.</summary>
    bool DespesaAguardaVinculo(Despesa despesa, MesReferencia mesReferencia);

    /// <summary>Se a despesa espera a compra dela com a fatura do mês já importada.</summary>
    bool DespesaEstaAConferir(DespesaMes despesaMes);

    /// <summary>
    /// Deixa a transação e a despesa, em memória, como a visão as enxerga, e devolve a despesa que de fato usa a transação
    /// nela. Quem chama decide se grava.
    /// </summary>
    /// <param name="despesaQueUsaATransacao">A despesa que usa a transação no estado gravado, se houver.</param>
    Maybe<Despesa> PrepararVinculo(Transacao transacao, Despesa despesa, Maybe<Despesa> despesaQueUsaATransacao);
}
