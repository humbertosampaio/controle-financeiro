using ControleFinanceiro.Agente.Ferramentas;
using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Sugestoes;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.AI;

namespace ControleFinanceiro.Agente.Vinculacao;

/// <summary>
/// Grava, depois da conversa e sem perguntar, as sugestões que atingem o limiar. O servidor refaz a regra a cada uma e pode
/// recusá-la.
/// </summary>
public sealed class VinculadorSugestoes
{
    private readonly IDestinoVinculos _destinoVinculos;

    public VinculadorSugestoes(IDestinoVinculos destinoVinculos)
    {
        _destinoVinculos = destinoVinculos;
    }

    /// <summary>
    /// Grava uma por vez, na ordem, e entrega cada vínculo ao destino assim que ele é gravado. A que o servidor recusa ou
    /// em que ele falha fica pendente, com o motivo, e as seguintes continuam. O cancelamento vale antes de cada sugestão e
    /// durante a gravação dela.
    /// </summary>
    /// <param name="mes">O mês da conciliação, de que são as despesas sugeridas.</param>
    public async Task<VinculacaoSugestoes> VincularAsync(
        MesReferencia mes,
        IEnumerable<SugestaoVinculo> sugestoes,
        NivelConfianca limiar,
        FerramentasVinculacao ferramentas,
        CancellationToken cancellationToken)
    {
        List<VinculoAutomaticoGravado> vinculosAutomaticos = [];
        List<SugestaoPendente> pendentes = [];
        foreach (SugestaoVinculo sugestao in sugestoes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!sugestao.PermiteVinculoAutomatico(limiar))
            {
                pendentes.Add(new SugestaoPendente(sugestao, Falha: null));
                continue;
            }

            Result gravacao = await GravarAsync(mes, sugestao, ferramentas.VincularAutomaticamente, cancellationToken);
            if (gravacao.IsFailure)
            {
                pendentes.Add(new SugestaoPendente(sugestao, gravacao.Error));
                continue;
            }

            VinculoAutomaticoGravado vinculo = new(sugestao.IdTransacao, sugestao.IdDespesa, sugestao.Confianca);
            vinculosAutomaticos.Add(vinculo);
            await _destinoVinculos.EntregarAsync(vinculo);
        }

        return new VinculacaoSugestoes(vinculosAutomaticos, VinculosEscolhidos: [], pendentes);
    }

    /// <summary>A confiança e os critérios vão pelo nome exato do domínio, que é o que o servidor aceita.</summary>
    private static async Task<Result> GravarAsync(
        MesReferencia mes,
        SugestaoVinculo sugestao,
        AIFunction vincular,
        CancellationToken cancellationToken)
    {
        AIFunctionArguments argumentos = ArgumentosVinculo.Montar(sugestao.IdTransacao, sugestao.IdDespesa, mes);
        argumentos[Tools.Parametros.Confianca] = sugestao.Confianca.Name;
        argumentos[Tools.Parametros.Criterios] = sugestao.Criterios.Itens.Select(criterio => criterio.Name).ToArray();

        return await ChamadaServidor
            .ChamarAsync(vincular, argumentos, cancellationToken)
            .Bind(resultado => ResultadoFerramentaServidor.ConferirSucesso(vincular.Name, ResultadoFerramentaServidor.Ler(resultado)));
    }
}
