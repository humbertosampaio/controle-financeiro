using ControleFinanceiro.Application;
using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Application.IA.Escritas;
using ControleFinanceiro.Application.IA.Saida;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace ControleFinanceiro.Mcp.Ferramentas;

/// <summary>
/// Grava, sem perguntar ao usuário, a sugestão do agente que atingiu o limiar de confiança. Quem a chama é o código do
/// agente, depois da conversa, e só ele liga a <see cref="Features.VinculoAutomatico"/>, sem a qual ela não é anunciada. A
/// meta e a regra <c>ask</c> valem para o Claude Code que ligue a flag por engano: a chamada ainda pede a aprovação do
/// usuário.
/// </summary>
[McpServerToolType]
internal sealed class VincularAutomaticamenteTool
{
    [McpServerTool(Name = Tools.VincularAutomaticamente, ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
    [McpMeta(MetaFerramenta.ExigeInteracaoUsuario, true)]
    [Description($"Uso do agente de conciliação, e não de uma conversa: para gravar um vínculo aprovado pelo usuário, use {Tools.ConfirmarVinculo}. Grava o vínculo sugerido de uma saída a uma despesa, com a confiança e os critérios, sem resumo a aprovar. Só grava quando o texto da saída identifica o beneficiário da despesa, ela aguarda vínculo no mês da saída e nenhuma outra saída ou despesa dele disputa o par, e não refaz o vínculo que o usuário desfez. {DescricaoFerramenta.GravacaoPrevista} Devolve a transação, a despesa como fica, o valor previsto e o resumo, ou o erro.")]
    public static async Task<VinculoParaModelo> Vincular(
        VinculoAutomaticoParaModeloService vinculoAutomatico,
        IUnitOfWork unitOfWork,
        [Description("O id da transação sugerida.")] Guid idTransacao,
        [Description("O id da despesa sugerida.")] Guid idDespesa,
        [Description("O mês da despesa, de 1 a 12.")] int mes,
        [Description("O ano do mês da despesa, com quatro dígitos.")] int ano,
        [Description("A confiança da sugestão, pelo nome. A baixa é recusada.")] string confianca,
        [Description("Os critérios que pesaram na sugestão, pelo nome: ao menos um.")] string[] criterios,
        CancellationToken cancellationToken)
    {
        VinculoParaModelo vinculado = await vinculoAutomatico.VincularAutomaticamenteAsync(
            idTransacao,
            idDespesa,
            mes,
            ano,
            confianca,
            criterios,
            cancellationToken);

        if (vinculado.EhSucesso)
            await unitOfWork.CommitAsync(cancellationToken);

        return vinculado;
    }
}
