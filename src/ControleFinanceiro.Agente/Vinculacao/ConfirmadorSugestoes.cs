using ControleFinanceiro.Agente.Ferramentas;
using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Domain.Transacoes;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.AI;
using System.Text.Json.Nodes;

namespace ControleFinanceiro.Agente.Vinculacao;

/// <summary>
/// Pergunta ao usuário, depois do <see cref="VinculadorSugestoes"/>, qual despesa vincular em cada sugestão pendente, e grava
/// só a que ele escolher, pelo resumo que ele leu.
/// </summary>
public sealed class ConfirmadorSugestoes
{
    private readonly IConfirmacaoVinculo _confirmacaoVinculo;
    private readonly IDestinoVinculos _destinoVinculos;

    public ConfirmadorSugestoes(IConfirmacaoVinculo confirmacaoVinculo, IDestinoVinculos destinoVinculos)
    {
        _confirmacaoVinculo = confirmacaoVinculo;
        _destinoVinculos = destinoVinculos;
    }

    /// <summary>
    /// Pergunta uma pendente por vez, na ordem, e entrega cada vínculo ao destino assim que ele é gravado. A prévia de cada
    /// opção é refeita na hora da pergunta, porque a resposta anterior pode ter ocupado a despesa. Continua pendente a que o
    /// usuário não quis vincular e, com o motivo, a que não tem mais opção, cuja prévia falhou ou que o servidor não gravou. Sem
    /// quem responda, nada é chamado.
    /// </summary>
    public async Task<VinculacaoSugestoes> ConfirmarAsync(
        VinculacaoSugestoes vinculacao,
        FerramentasConfirmacao ferramentas,
        CancellationToken cancellationToken)
    {
        if (!_confirmacaoVinculo.PodePerguntar)
            return vinculacao;

        List<VinculoEscolhidoGravado> vinculosEscolhidos = [];
        List<SugestaoPendente> pendentes = [];
        foreach (SugestaoPendente pendente in vinculacao.Pendentes)
        {
            cancellationToken.ThrowIfCancellationRequested();

            Result<Maybe<VinculoEscolhidoGravado>> confirmacao = await PreverOpcoesAsync(pendente.Sugestao, ferramentas.PreverVinculo, cancellationToken)
                .Bind(opcoes => PerguntarEGravarAsync(pendente.Sugestao.IdTransacao, opcoes, ferramentas.ConfirmarVinculo, cancellationToken));
            if (confirmacao.IsFailure)
            {
                pendentes.Add(pendente with { Falha = confirmacao.Error });
                continue;
            }

            if (confirmacao.Value.HasNoValue)
            {
                pendentes.Add(pendente);
                continue;
            }

            VinculoEscolhidoGravado vinculo = confirmacao.Value.Value;
            vinculosEscolhidos.Add(vinculo);
            await _destinoVinculos.EntregarAsync(vinculo);
        }

        return vinculacao with { VinculosEscolhidos = vinculosEscolhidos, Pendentes = pendentes };
    }

    /// <summary>
    /// A despesa sugerida e as alternativas, nessa ordem, sem as que o servidor recusa agora. Falha quando não sobra nenhuma,
    /// com o motivo da sugerida, e quando o servidor não responde a uma prévia: o usuário escolheria sem saber que falta uma
    /// opção.
    /// </summary>
    private static async Task<Result<OpcaoVinculo[]>> PreverOpcoesAsync(
        SugestaoVinculo sugestao,
        AIFunction preverVinculo,
        CancellationToken cancellationToken)
    {
        List<Result<OpcaoVinculo>> previas = [];
        foreach (IdDespesa idDespesa in sugestao.Alternativas.Prepend(sugestao.IdDespesa))
        {
            Result<JsonObject> conteudo = await ChamarAsync(preverVinculo, MontarPar(sugestao.IdTransacao, idDespesa), cancellationToken)
                .Bind(resposta => ResultadoFerramentaServidor.ConferirResposta(preverVinculo.Name, resposta));
            if (conteudo.IsFailure)
                return conteudo.ConvertFailure<OpcaoVinculo[]>();

            previas.Add(ResultadoFerramentaServidor
                .LerTexto(preverVinculo.Name, conteudo.Value, VinculoParaModelo.Campos.Resumo)
                .Map(resumo => new OpcaoVinculo(idDespesa, resumo)));
        }

        OpcaoVinculo[] opcoes = previas
            .Where(previa => previa.IsSuccess)
            .Select(previa => previa.Value)
            .ToArray();
        return opcoes.Length > 0 ? opcoes : previas[0].ConvertFailure<OpcaoVinculo[]>();
    }

    private async Task<Result<Maybe<VinculoEscolhidoGravado>>> PerguntarEGravarAsync(
        IdTransacao idTransacao,
        OpcaoVinculo[] opcoes,
        AIFunction confirmarVinculo,
        CancellationToken cancellationToken)
    {
        Maybe<OpcaoVinculo> opcaoEscolhida = await _confirmacaoVinculo.EscolherAsync(opcoes, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        if (opcaoEscolhida.HasNoValue)
            return Maybe<VinculoEscolhidoGravado>.None;

        (IdDespesa idDespesa, string resumo) = opcaoEscolhida.Value;
        AIFunctionArguments argumentos = MontarPar(idTransacao, idDespesa);
        argumentos[Tools.Parametros.Resumo] = resumo;

        return await ChamarAsync(confirmarVinculo, argumentos, cancellationToken)
            .Bind(conteudo => ResultadoFerramentaServidor.ConferirSucesso(confirmarVinculo.Name, conteudo))
            .Map(() => Maybe.From(new VinculoEscolhidoGravado(idTransacao, idDespesa)));
    }

    private static Task<Result<JsonObject?>> ChamarAsync(AIFunction ferramenta, AIFunctionArguments argumentos, CancellationToken cancellationToken) =>
        ChamadaServidor.ChamarAsync(ferramenta, argumentos, cancellationToken).Map(ResultadoFerramentaServidor.Ler);

    private static AIFunctionArguments MontarPar(IdTransacao idTransacao, IdDespesa idDespesa)
    {
        return new AIFunctionArguments
        {
            [Tools.Parametros.IdTransacao] = idTransacao.Value,
            [Tools.Parametros.IdDespesa] = idDespesa.Value,
        };
    }
}
