using ControleFinanceiro.Agente.Conversa;
using ControleFinanceiro.Agente.Ferramentas;
using ControleFinanceiro.Agente.Options;
using ControleFinanceiro.Agente.Servidor;
using ControleFinanceiro.Agente.Vinculacao;
using ControleFinanceiro.Application.Conciliacao;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Sugestoes;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Client;

namespace ControleFinanceiro.Agente;

/// <summary>
/// A entrada do agente para qualquer host: conecta ao servidor MCP, separa as ferramentas permitidas, conduz a conversa de
/// conciliação do mês e, com o <see cref="AgenteOptions.LimiarVinculoAutomatico"/>, grava depois dela as sugestões que o
/// atingem.
/// </summary>
public sealed class AgenteConciliacao
{
    private readonly ServidorConciliacao _servidorConciliacao;
    private readonly ConversaConciliacao _conversaConciliacao;
    private readonly VinculadorSugestoes _vinculadorSugestoes;
    private readonly IDestinoSugestoes _destinoSugestoes;
    private readonly AgenteOptions _opcoes;

    public AgenteConciliacao(
        ServidorConciliacao servidorConciliacao,
        ConversaConciliacao conversaConciliacao,
        VinculadorSugestoes vinculadorSugestoes,
        IDestinoSugestoes destinoSugestoes,
        IOptions<AgenteOptions> opcoes)
    {
        _servidorConciliacao = servidorConciliacao;
        _conversaConciliacao = conversaConciliacao;
        _vinculadorSugestoes = vinculadorSugestoes;
        _destinoSugestoes = destinoSugestoes;
        _opcoes = opcoes.Value;
    }

    /// <summary>
    /// Concilia o mês. As sugestões aceitas vão ao destino que o host registrou, durante a conversa; falha, sem gravar nada,
    /// quando o servidor não anuncia as ferramentas permitidas, uma listagem falha ou a conversa não termina.
    /// </summary>
    public async Task<Result<ResultadoConciliacao>> ConciliarAsync(MesReferencia mes, CancellationToken cancellationToken)
    {
        Maybe<NivelConfianca> limiar = _opcoes.ObterLimiarVinculoAutomatico();

        return limiar.HasValue
            ? await ConciliarEVincularAsync(mes, limiar.Value, cancellationToken)
            : await ConciliarSemVincularAsync(mes, cancellationToken);
    }

    private async Task<Result<ResultadoConciliacao>> ConciliarSemVincularAsync(MesReferencia mes, CancellationToken cancellationToken)
    {
        await using McpClient cliente = await _servidorConciliacao.ConectarAsync(cancellationToken);
        IList<McpClientTool> anunciadas = await cliente.ListToolsAsync(cancellationToken: cancellationToken);

        return await ConversarAsync(mes, anunciadas, cancellationToken)
            .Map(relato => new ResultadoConciliacao(relato, VinculacaoSugestoes.DeixarPendentes(relato.Aceitas)));
    }

    /// <summary>
    /// A ferramenta que grava é conferida antes da conversa: com um servidor publicado que ainda não a tem, falha sem gastar
    /// tokens.
    /// </summary>
    private async Task<Result<ResultadoConciliacao>> ConciliarEVincularAsync(MesReferencia mes, NivelConfianca limiar, CancellationToken cancellationToken)
    {
        await using McpClient cliente = await _servidorConciliacao.ConectarComVinculoAutomaticoAsync(cancellationToken);
        IList<McpClientTool> anunciadas = await cliente.ListToolsAsync(cancellationToken: cancellationToken);

        Result<AIFunction> vincular = FerramentasPermitidas.SelecionarVinculoAutomatico(anunciadas);
        if (vincular.IsFailure)
            return Result.Failure<ResultadoConciliacao>(vincular.Error);

        FerramentasVinculacao ferramentas = new(vincular.Value);
        return await ConversarAsync(mes, anunciadas, cancellationToken)
            .Map(async relato => new ResultadoConciliacao(
                relato,
                await _vinculadorSugestoes.VincularAsync(relato.Aceitas, limiar, ferramentas, cancellationToken)));
    }

    private Task<Result<RelatoConciliacao>> ConversarAsync(MesReferencia mes, IList<McpClientTool> anunciadas, CancellationToken cancellationToken)
    {
        return FerramentasPermitidas
            .Selecionar(anunciadas)
            .Bind(ferramentas => _conversaConciliacao.ConciliarAsync(mes, ferramentas, _destinoSugestoes, cancellationToken));
    }
}
