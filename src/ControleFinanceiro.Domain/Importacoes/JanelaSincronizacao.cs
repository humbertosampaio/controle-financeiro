using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Importacoes;

/// <summary>
/// O que uma sincronização com o Open Finance pode pedir à fonte: o dia em que ela acontece e, quando há, o período
/// escolhido para todas as contas e cartões, no lugar do padrão de cada um. Nenhum período da janela termina depois de hoje. O
/// padrão se limita aos <see cref="MesesPeriodoPadrao"/> meses; o escolhido pode começar antes, para ler tudo o que a fonte guarda.
/// </summary>
public sealed class JanelaSincronizacao : ValueObject
{
    /// <summary>Quantos meses o período padrão alcança.</summary>
    private const int MesesPeriodoPadrao = 12;

    private readonly Maybe<Periodo> _periodoEscolhido;

    /// <summary>O dia da sincronização, em que o período padrão de cada conta e cartão termina.</summary>
    public DateOnly Hoje { get; }

    private JanelaSincronizacao(DateOnly hoje, Maybe<Periodo> periodoEscolhido)
    {
        Hoje = hoje;
        _periodoEscolhido = periodoEscolhido;
    }

    /// <summary>
    /// A janela da sincronização em <paramref name="hoje"/>. Falha quando o período escolhido termina depois de
    /// <paramref name="hoje"/>.
    /// </summary>
    /// <param name="periodoEscolhido">O período de todas as contas e cartões; nada para o padrão de cada um.</param>
    public static Result<JanelaSincronizacao, ErroPeriodoFuturo> Criar(DateOnly hoje, Maybe<Periodo> periodoEscolhido)
    {
        if (periodoEscolhido.TryGetValue(out Periodo? escolhido) && escolhido.Fim > hoje)
            return ErroPeriodoFuturo.Instancia;

        return new JanelaSincronizacao(hoje, periodoEscolhido);
    }

    /// <summary>
    /// O período do extrato da conta: o escolhido, quando há; senão, o padrão. O padrão, na primeira sincronização, são os
    /// <see cref="MesesPeriodoPadrao"/> meses até <see cref="Hoje"/>; depois, o
    /// <see cref="ImportacaoExtrato.ObterPeriodoReleitura"/> da última importação, com o início limitado a esses meses. Uma
    /// conta sem sincronizar há mais tempo que isso fica com o buraco que o
    /// <see cref="ImportacaoExtrato.PeriodoNaoImportado"/> aponta.
    /// </summary>
    /// <param name="ultimaImportacaoConta">A importação mais recente do extrato da conta; nada na primeira sincronização.</param>
    public Periodo ObterPeriodoConta(Maybe<ImportacaoExtrato> ultimaImportacaoConta)
    {
        if (_periodoEscolhido.TryGetValue(out Periodo? escolhido))
            return escolhido;

        Periodo padrao = ObterPeriodoPadrao(Hoje);

        if (!ultimaImportacaoConta.TryGetValue(out ImportacaoExtrato? ultima))
            return padrao;

        Periodo releitura = ultima.ObterPeriodoReleitura(Hoje);

        return releitura.Inicio < padrao.Inicio ? padrao : releitura;
    }

    /// <summary>
    /// O período das faturas do cartão: o escolhido, quando há; senão, os <see cref="MesesPeriodoPadrao"/> meses até
    /// <see cref="Hoje"/>, em toda sincronização. A fatura fechada não muda, e a já importada não é regravada, só tem o
    /// total conferido, então não há releitura pela última importação: a estimativa do ciclo do cartão novo recebe todas
    /// as faturas da fonte, e a fatura recusada volta na sincronização seguinte.
    /// </summary>
    public Periodo ObterPeriodoCartao() =>
        _periodoEscolhido.TryGetValue(out Periodo? escolhido) ? escolhido : ObterPeriodoPadrao(Hoje);

    /// <summary>Os <see cref="MesesPeriodoPadrao"/> meses até <paramref name="hoje"/>.</summary>
    private static Periodo ObterPeriodoPadrao(DateOnly hoje) => Periodo.Criar(hoje.AddMonths(-MesesPeriodoPadrao), hoje).Value;

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Hoje;
        yield return _periodoEscolhido.GetValueOrDefault();
    }
}
