using ControleFinanceiro.Agente.Conversa;
using ControleFinanceiro.Agente.Ferramentas;
using ControleFinanceiro.Agente.Servidor;
using ControleFinanceiro.Application.Conciliacao;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using CSharpFunctionalExtensions;
using ModelContextProtocol.Client;

namespace ControleFinanceiro.Agente;

/// <summary>
/// A entrada do agente para qualquer host: conecta ao servidor MCP, separa as ferramentas permitidas e conduz a conversa
/// de conciliação do mês.
/// </summary>
public sealed class AgenteConciliacao
{
    private readonly ServidorConciliacao _servidorConciliacao;
    private readonly ConversaConciliacao _conversaConciliacao;
    private readonly IDestinoSugestoes _destinoSugestoes;

    public AgenteConciliacao(ServidorConciliacao servidorConciliacao, ConversaConciliacao conversaConciliacao, IDestinoSugestoes destinoSugestoes)
    {
        _servidorConciliacao = servidorConciliacao;
        _conversaConciliacao = conversaConciliacao;
        _destinoSugestoes = destinoSugestoes;
    }

    /// <summary>
    /// Concilia o mês. As sugestões aceitas vão ao destino que o host registrou, durante a conversa; falha quando o servidor não anuncia as
    /// ferramentas permitidas, uma listagem falha ou a conversa não termina.
    /// </summary>
    public async Task<Result<RelatoConciliacao>> ConciliarAsync(MesReferencia mes, CancellationToken cancellationToken)
    {
        await using McpClient cliente = await _servidorConciliacao.ConectarAsync(cancellationToken);
        IList<McpClientTool> anunciadas = await cliente.ListToolsAsync(cancellationToken: cancellationToken);

        return await FerramentasPermitidas
            .Selecionar(anunciadas)
            .Bind(ferramentas => _conversaConciliacao.ConciliarAsync(mes, ferramentas, _destinoSugestoes, cancellationToken));
    }
}
