using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// O período que a sincronização pede à fonte do Open Finance. Termina sempre em hoje, e nunca começa antes do
/// histórico que o Open Finance guarda.
/// </summary>
public static class JanelaSincronizacaoService
{
    /// <summary>Quantos meses de histórico o Open Finance dá a ler.</summary>
    internal const int MesesHistorico = 12;

    /// <summary>
    /// O período padrão do extrato da conta, quando a sincronização não pede outro: na primeira sincronização, os
    /// <see cref="MesesHistorico"/> meses até <paramref name="hoje"/>; depois, o
    /// <see cref="ImportacaoExtrato.ObterPeriodoReleitura"/> da última importação, com o início limitado ao histórico.
    /// Uma conta sem sincronizar há mais tempo que isso fica com o buraco que o
    /// <see cref="ImportacaoExtrato.PeriodoNaoImportado"/> aponta.
    /// </summary>
    /// <param name="ultimaImportacaoConta">A importação mais recente do extrato da conta; nada na primeira sincronização.</param>
    public static Periodo ObterPeriodoConta(Maybe<ImportacaoExtrato> ultimaImportacaoConta, DateOnly hoje)
    {
        Periodo historico = Periodo.Criar(hoje.AddMonths(-MesesHistorico), hoje).Value;

        if (ultimaImportacaoConta.HasNoValue)
            return historico;

        Periodo releitura = ultimaImportacaoConta.Value.ObterPeriodoReleitura(hoje);

        return releitura.Inicio < historico.Inicio ? historico : releitura;
    }
}
