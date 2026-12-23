using ControleFinanceiro.Agente.Conversa;
using ControleFinanceiro.Agente.Ferramentas;
using ControleFinanceiro.Agente.Servidor;
using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.AI;
using ModelContextProtocol.Client;

namespace ControleFinanceiro.Agente.Avaliacao;

/// <summary>
/// A entrada da avaliação do agente para qualquer host: conecta ao servidor em modo de avaliação, lê o gabarito do mês,
/// conduz a mesma conversa da conciliação com as sugestões guardadas em memória e compara as duas. Nada é gravado: o
/// servidor nesse modo não tem ferramenta que grave, e o gabarito nunca vai ao modelo.
/// </summary>
public sealed class AvaliacaoConciliacao
{
    private readonly ServidorConciliacao _servidorConciliacao;
    private readonly ConversaConciliacao _conversaConciliacao;

    public AvaliacaoConciliacao(ServidorConciliacao servidorConciliacao, ConversaConciliacao conversaConciliacao)
    {
        _servidorConciliacao = servidorConciliacao;
        _conversaConciliacao = conversaConciliacao;
    }

    /// <summary>
    /// Avalia o mês. Falha quando o servidor não anuncia as ferramentas permitidas, não devolve o gabarito ou uma
    /// listagem, ou a conversa não termina.
    /// </summary>
    public async Task<Result<RelatorioAvaliacao>> AvaliarAsync(MesReferencia mes, CancellationToken cancellationToken)
    {
        await using McpClient cliente = await _servidorConciliacao.ConectarReabertoAsync(cancellationToken);
        IList<McpClientTool> anunciadas = await cliente.ListToolsAsync(cancellationToken: cancellationToken);

        Result<FerramentasAvaliacao> ferramentas = FerramentasPermitidas.SelecionarParaAvaliacao(anunciadas);
        if (ferramentas.IsFailure)
            return Result.Failure<RelatorioAvaliacao>(ferramentas.Error);

        AIFunctionArguments mesAvaliado = new() { [Tools.Parametros.Mes] = mes.Mes, [Tools.Parametros.Ano] = mes.Ano };
        Result<IReadOnlyList<VinculoEsperado>> gabarito = await ChamadaServidor
            .ChamarAsync(ferramentas.Value.Gabarito, mesAvaliado, cancellationToken)
            .Bind(GabaritoConciliacao.Ler);
        if (gabarito.IsFailure)
            return Result.Failure<RelatorioAvaliacao>(gabarito.Error);

        SugestoesColetadas sugestoes = new();
        Result<RelatoConciliacao> relato = await _conversaConciliacao.ConciliarAsync(
            mes,
            ferramentas.Value.Conciliacao,
            sugestoes,
            cancellationToken);

        return relato.Map(r => ComparacaoGabarito.Comparar(gabarito.Value, sugestoes.Sugestoes, r));
    }
}
