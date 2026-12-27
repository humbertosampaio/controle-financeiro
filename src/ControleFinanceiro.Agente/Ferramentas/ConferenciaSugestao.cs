using ControleFinanceiro.Agente.Conversa;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Domain.Transacoes;
using CSharpFunctionalExtensions;
using System.Diagnostics.CodeAnalysis;

namespace ControleFinanceiro.Agente.Ferramentas;

/// <summary>
/// Confere os argumentos que o modelo passou às ferramentas de registro contra o que a conversa já viu e decidiu, e os
/// traduz para os tipos do domínio. A recusa é um <see cref="MotivoRecusaSugestao"/>; a prévia do servidor fica de fora.
/// </summary>
public static class ConferenciaSugestao
{
    /// <summary>
    /// A alternativa não disputa a despesa: aceita a que já foi sugerida para outra transação, e não a ocupa.
    /// </summary>
    public static Result<SugestaoVinculo, MotivoRecusaSugestao> ConferirSugestao(
        EstadoConciliacao estado,
        Guid idTransacao,
        Guid idDespesa,
        string confianca,
        IReadOnlyCollection<string>? criterios,
        string motivo,
        IEnumerable<Guid>? alternativas)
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
        Maybe<NivelConfianca> nivel = LeituraSmartEnum.LerPeloNome<NivelConfianca>(confianca);
        if (nivel.HasNoValue)
            return MotivoRecusaSugestao.ConfiancaInvalida;
        if (!LerCriterios(criterios, out CriteriosSugestao? criteriosLidos))
            return MotivoRecusaSugestao.CriterioInvalido;

        Result<TextoObrigatorio> motivoLido = TextoObrigatorio.Criar(motivo);
        if (motivoLido.IsFailure)
            return MotivoRecusaSugestao.MotivoVazio;

        Guid[] idsAlternativas = (alternativas ?? []).ToArray();
        if (!idsAlternativas.All(id => IdDespesa.TryFrom(id, out IdDespesa alternativa) && estado.DespesaListada(alternativa)))
            return MotivoRecusaSugestao.AlternativaInvalida;

        return SugestaoVinculo
            .Criar(transacao, despesa, nivel.Value, criteriosLidos, motivoLido.Value, idsAlternativas.Select(IdDespesa.From))
            .MapError(_ => MotivoRecusaSugestao.AlternativaInvalida);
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
            Maybe<CriterioSugestao> criterio = LeituraSmartEnum.LerPeloNome<CriterioSugestao>(nome);
            if (criterio.HasNoValue)
                return false;

            lidos.Add(criterio.Value);
        }

        criterios = (CriteriosSugestao)lidos.ToArray();
        return true;
    }
}
