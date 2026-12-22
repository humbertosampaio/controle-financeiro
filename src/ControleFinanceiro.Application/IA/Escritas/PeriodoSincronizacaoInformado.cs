using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using CSharpFunctionalExtensions;
using System.Globalization;

namespace ControleFinanceiro.Application.IA.Escritas;

/// <summary>
/// O período da sincronização com o Open Finance que o modelo pede, lido dos dois textos da ferramenta. Se ele cabe no
/// histórico do Open Finance, quem decide é a <see cref="Domain.Importacoes.JanelaSincronizacao"/>.
/// </summary>
public static class PeriodoSincronizacaoInformado
{
    private const string FormatoData = "yyyy-MM-dd";

    /// <param name="inicio">Vem do modelo: vazio, junto com o fim, pede o período padrão de cada conta e cartão.</param>
    /// <param name="fim">Vem do modelo: vazio, junto com o início, pede o período padrão de cada conta e cartão.</param>
    /// <returns>Nada, quando os dois vêm vazios; o período, quando os dois são datas válidas em ordem.</returns>
    public static Result<Maybe<Periodo>, ErroParaModelo> Ler(string inicio, string fim)
    {
        bool inicioVazio = string.IsNullOrEmpty(inicio);
        bool fimVazio = string.IsNullOrEmpty(fim);

        if (inicioVazio && fimVazio)
            return Maybe<Periodo>.None;

        if (inicioVazio || fimVazio)
            return ErrosParaModelo.Sincronizacao.PeriodoIncompleto;

        if (!TentarLerData(inicio, out DateOnly dataInicio) || !TentarLerData(fim, out DateOnly dataFim))
            return ErrosParaModelo.Sincronizacao.DataInvalida;

        return Periodo
            .Criar(dataInicio, dataFim)
            .Map(periodo => (Maybe<Periodo>)periodo)
            .MapError(_ => ErrosParaModelo.Sincronizacao.PeriodoInvalido);
    }

    private static bool TentarLerData(string texto, out DateOnly data)
    {
        return DateOnly.TryParseExact(texto, FormatoData, CultureInfo.InvariantCulture, DateTimeStyles.None, out data);
    }
}
