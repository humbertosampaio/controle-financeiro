using Ardalis.SmartEnum;
using ControleFinanceiro.Agente.Conversa;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Domain.Transacoes;
using CSharpFunctionalExtensions;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace ControleFinanceiro.Agente.Ferramentas;

/// <summary>
/// Confere os argumentos que o modelo passou às ferramentas de registro contra o que a conversa já viu e decidiu, e os
/// traduz para os tipos do domínio. A recusa é um <see cref="MotivoRecusaSugestao"/>; a prévia do servidor fica de fora.
/// </summary>
public static class ConferenciaSugestao
{
    private const CompareOptions SemCaixaNemAcento = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;

    public static Result<SugestaoVinculo, MotivoRecusaSugestao> ConferirSugestao(
        EstadoConciliacao estado,
        Guid idTransacao,
        Guid idDespesa,
        string confianca,
        IReadOnlyCollection<string>? criterios,
        string motivo)
    {
        IdTransacao transacao = IdTransacao.From(idTransacao);
        IdDespesa despesa = IdDespesa.From(idDespesa);

        UnitResult<MotivoRecusaSugestao> conferenciaTransacao = estado.ConferirTransacao(transacao);
        if (conferenciaTransacao.IsFailure)
            return conferenciaTransacao.Error;
        if (!estado.DespesaListada(despesa))
            return MotivoRecusaSugestao.DespesaDesconhecida;
        if (estado.DespesaSugerida(despesa))
            return MotivoRecusaSugestao.DespesaJaSugerida;
        Maybe<NivelConfianca> nivel = LerPeloNome<NivelConfianca>(confianca);
        if (nivel.HasNoValue)
            return MotivoRecusaSugestao.ConfiancaInvalida;
        if (!LerCriterios(criterios, out CriteriosSugestao? criteriosLidos))
            return MotivoRecusaSugestao.CriterioInvalido;

        Result<TextoObrigatorio> motivoLido = TextoObrigatorio.Criar(motivo);
        if (motivoLido.IsFailure)
            return MotivoRecusaSugestao.MotivoVazio;

        return new SugestaoVinculo(transacao, despesa, nivel.Value, criteriosLidos, motivoLido.Value);
    }

    public static Result<TransacaoSemSugestao, MotivoRecusaSugestao> ConferirSemSugestao(
        EstadoConciliacao estado,
        Guid idTransacao,
        string motivo)
    {
        IdTransacao transacao = IdTransacao.From(idTransacao);

        UnitResult<MotivoRecusaSugestao> conferenciaTransacao = estado.ConferirTransacao(transacao);
        if (conferenciaTransacao.IsFailure)
            return conferenciaTransacao.Error;

        return TextoObrigatorio.Criar(motivo)
            .Map(motivoLido => new TransacaoSemSugestao(transacao, motivoLido))
            .MapError(_ => MotivoRecusaSugestao.MotivoVazio);
    }

    /// <summary>Os critérios pelo nome; falha sem critério ou com um nome fora da lista.</summary>
    private static bool LerCriterios(IReadOnlyCollection<string>? nomes, [NotNullWhen(true)] out CriteriosSugestao? criterios)
    {
        criterios = null;
        if (nomes is null || nomes.Count == 0)
            return false;

        List<CriterioSugestao> lidos = [];
        foreach (string nome in nomes)
        {
            Maybe<CriterioSugestao> criterio = LerPeloNome<CriterioSugestao>(nome);
            if (criterio.HasNoValue)
                return false;

            lidos.Add(criterio.Value);
        }

        criterios = (CriteriosSugestao)lidos.ToArray();
        return true;
    }

    /// <summary>
    /// O item com o nome, sem diferenciar maiúsculas nem acentos: o modelo pode escrever "Media" ou "Beneficiário", e a
    /// grafia não muda o que ele quis dizer.
    /// </summary>
    private static Maybe<T> LerPeloNome<T>(string? nome)
        where T : SmartEnum<T>
    {
        return SmartEnum<T>.List.TryFirst(item =>
            string.Compare(item.Name, nome, CultureInfo.InvariantCulture, SemCaixaNemAcento) == 0);
    }
}
