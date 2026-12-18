using ControleFinanceiro.Agente.Conversa;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Domain.Transacoes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Agente.Ferramentas;

/// <summary>
/// Confere os argumentos que o modelo passou às ferramentas de registro contra o que a conversa já viu e decidiu, e os
/// traduz para os tipos do domínio. A recusa é um <see cref="MotivoRecusaSugestao"/>; a prévia do servidor fica de fora.
/// </summary>
public static class ConferenciaSugestao
{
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

        if (!estado.TransacaoListada(transacao))
            return MotivoRecusaSugestao.TransacaoDesconhecida;
        if (estado.TransacaoAvaliada(transacao))
            return MotivoRecusaSugestao.TransacaoJaAvaliada;
        if (!estado.DespesaListada(despesa))
            return MotivoRecusaSugestao.DespesaDesconhecida;
        if (estado.DespesaSugerida(despesa))
            return MotivoRecusaSugestao.DespesaJaSugerida;
        if (!NivelConfianca.TryFromName(confianca, ignoreCase: true, out NivelConfianca nivel))
            return MotivoRecusaSugestao.ConfiancaInvalida;
        if (!LerCriterios(criterios, out CriterioSugestao[] criteriosLidos))
            return MotivoRecusaSugestao.CriterioInvalido;

        Result<TextoObrigatorio> motivoLido = TextoObrigatorio.Criar(motivo);
        if (motivoLido.IsFailure)
            return MotivoRecusaSugestao.MotivoVazio;

        // Os critérios e o motivo já foram conferidos acima: uma falha aqui é de uma regra nova da sugestão.
        return SugestaoVinculo.Criar(transacao, despesa, nivel, criteriosLidos, motivoLido.Value)
            .MapError(_ => MotivoRecusaSugestao.SugestaoInvalida);
    }

    public static Result<TransacaoSemSugestao, MotivoRecusaSugestao> ConferirSemSugestao(
        EstadoConciliacao estado,
        Guid idTransacao,
        string motivo)
    {
        IdTransacao transacao = IdTransacao.From(idTransacao);

        if (!estado.TransacaoListada(transacao))
            return MotivoRecusaSugestao.TransacaoDesconhecida;
        if (estado.TransacaoAvaliada(transacao))
            return MotivoRecusaSugestao.TransacaoJaAvaliada;

        return TextoObrigatorio.Criar(motivo)
            .Map(motivoLido => new TransacaoSemSugestao(transacao, motivoLido))
            .MapError(_ => MotivoRecusaSugestao.MotivoVazio);
    }

    /// <summary>Os critérios pelo nome, sem diferenciar maiúsculas; falha sem critério ou com um nome fora da lista.</summary>
    private static bool LerCriterios(IReadOnlyCollection<string>? nomes, out CriterioSugestao[] criterios)
    {
        criterios = [];
        if (nomes is null || nomes.Count == 0)
            return false;

        List<CriterioSugestao> lidos = [];
        foreach (string nome in nomes)
        {
            if (!CriterioSugestao.TryFromName(nome, ignoreCase: true, out CriterioSugestao criterio))
                return false;

            lidos.Add(criterio);
        }

        criterios = lidos.ToArray();
        return true;
    }
}
