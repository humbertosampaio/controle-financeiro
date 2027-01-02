using ControleFinanceiro.Domain.Shared.Extensions;
using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Prevê a receita que ainda deve entrar num mês, pelo que entrou nos meses de referência. Só a renda das empresas e os
/// rendimentos são previstos, cada um em separado: o que vem de terceiros é irregular.
/// </summary>
public static class PrevisaoReceitaService
{
    private const int QuantidadeMesesReferencia = 3;

    /// <summary>
    /// Os meses de que a previsão do <paramref name="mes"/> parte: os últimos completos, anteriores ao
    /// <paramref name="mesCorrente"/>, em ordem. Vazio no mês que já passou, que não tem previsão.
    /// </summary>
    public static IReadOnlyList<MesReferencia> ListarMesesReferencia(MesReferencia mes, MesReferencia mesCorrente)
    {
        if (mes < mesCorrente)
            return [];

        Periodo periodo = Periodo.Criar(mesCorrente.Anterior(QuantidadeMesesReferencia).Inicio, mesCorrente.Anterior().Fim).Value;

        return MesReferencia.Entre(periodo);
    }

    /// <summary>
    /// O que falta receber para cada receita prevista chegar à mediana dos meses de referência; zero na que já chegou ou
    /// passou dela. A mediana faz um mês atípico pesar pouco.
    /// </summary>
    /// <param name="entradasMesesReferencia">
    /// As entradas de cada mês de referência com extrato, inclusive o que não teve receita, que puxa a mediana para baixo. Sem
    /// nenhum, não há previsão.
    /// </param>
    public static ReaisNaoNegativo CalcularReceitaAReceber(
        ComposicaoEntradas entradasMes,
        IReadOnlyCollection<ComposicaoEntradas> entradasMesesReferencia)
    {
        if (entradasMesesReferencia.Count == 0)
            return ReaisNaoNegativo.Zero;

        ReaisNaoNegativo[] partes =
        [
            CalcularFaltante(entradasMes.RendaEmpresas, entradasMesesReferencia.Select(e => e.RendaEmpresas)),
            CalcularFaltante(entradasMes.Rendimentos, entradasMesesReferencia.Select(e => e.Rendimentos))
        ];

        return partes.Sum(parte => parte);
    }

    private static ReaisNaoNegativo CalcularFaltante(ReaisNaoNegativo recebido, IEnumerable<ReaisNaoNegativo> recebidoMesesReferencia)
    {
        ReaisNaoNegativo esperado = recebidoMesesReferencia.Mediana();

        return (ReaisNaoNegativo)decimal.Max(esperado - recebido, decimal.Zero);
    }
}
