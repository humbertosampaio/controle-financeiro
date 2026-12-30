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
/// conciliação do mês e, depois dela, grava as sugestões que atingem o <see cref="AgenteOptions.LimiarVinculoAutomatico"/> e
/// pergunta ao usuário sobre as outras.
/// </summary>
public sealed class AgenteConciliacao
{
    private readonly ServidorConciliacao _servidorConciliacao;
    private readonly ConversaConciliacao _conversaConciliacao;
    private readonly VinculadorSugestoes _vinculadorSugestoes;
    private readonly ConfirmadorSugestoes _confirmadorSugestoes;
    private readonly IDestinoSugestoes _destinoSugestoes;
    private readonly AgenteOptions _opcoes;

    public AgenteConciliacao(
        ServidorConciliacao servidorConciliacao,
        ConversaConciliacao conversaConciliacao,
        VinculadorSugestoes vinculadorSugestoes,
        ConfirmadorSugestoes confirmadorSugestoes,
        IDestinoSugestoes destinoSugestoes,
        IOptions<AgenteOptions> opcoes)
    {
        _servidorConciliacao = servidorConciliacao;
        _conversaConciliacao = conversaConciliacao;
        _vinculadorSugestoes = vinculadorSugestoes;
        _confirmadorSugestoes = confirmadorSugestoes;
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

        return await ConversarEConfirmarAsync(
            mes,
            anunciadas,
            aceitas => Task.FromResult(VinculacaoSugestoes.DeixarPendentes(aceitas)),
            cancellationToken);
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
        return await ConversarEConfirmarAsync(
            mes,
            anunciadas,
            aceitas => _vinculadorSugestoes.VincularAsync(mes, aceitas, limiar, ferramentas, cancellationToken),
            cancellationToken);
    }

    /// <summary>
    /// A conversa, o <paramref name="vincular"/> das sugestões aceitas nela e, por último, a pergunta sobre as que ele deixou
    /// pendentes.
    /// </summary>
    private async Task<Result<ResultadoConciliacao>> ConversarEConfirmarAsync(
        MesReferencia mes,
        IList<McpClientTool> anunciadas,
        Func<IReadOnlyList<SugestaoVinculo>, Task<VinculacaoSugestoes>> vincular,
        CancellationToken cancellationToken)
    {
        Result<FerramentasConciliacao> ferramentasConciliacao = FerramentasPermitidas.Selecionar(anunciadas);
        Result<AIFunction> confirmarVinculo = FerramentasPermitidas.SelecionarConfirmacaoVinculo(anunciadas);
        Result selecao = Result.Combine(ferramentasConciliacao, confirmarVinculo);
        if (selecao.IsFailure)
            return selecao.ConvertFailure<ResultadoConciliacao>();

        FerramentasConfirmacao ferramentasConfirmacao = new(ferramentasConciliacao.Value.PreverVinculo, confirmarVinculo.Value);
        return await _conversaConciliacao
            .ConciliarAsync(mes, ferramentasConciliacao.Value, _destinoSugestoes, cancellationToken)
            .Map(async relato =>
            {
                VinculacaoSugestoes vinculacao = await vincular(relato.Aceitas);
                return new ResultadoConciliacao(
                    relato,
                    await _confirmadorSugestoes.ConfirmarAsync(mes, vinculacao, ferramentasConfirmacao, cancellationToken));
            });
    }
}
