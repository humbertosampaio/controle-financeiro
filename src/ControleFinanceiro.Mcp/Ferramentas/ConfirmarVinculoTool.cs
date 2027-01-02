using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Application.IA.Escritas;
using ControleFinanceiro.Application.IA.Saida;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace ControleFinanceiro.Mcp.Ferramentas;

/// <summary>
/// Grava o vínculo que o usuário aprovou no cliente. A meta pede ao cliente a aprovação do usuário em toda chamada, e o
/// resumo vem primeiro nos argumentos para ser o que ele lê primeiro no pedido.
/// </summary>
[McpServerToolType]
internal sealed class ConfirmarVinculoTool
{
    [McpServerTool(Name = Tools.ConfirmarVinculo, ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
    [McpMeta(MetaFerramenta.ExigeInteracaoUsuario, true)]
    [Description($"Grava o vínculo de uma saída a uma despesa, depois de {Tools.PreverVinculo}. O usuário aprova a chamada no cliente, lendo o resumo; sem a aprovação, nada é gravado. Use os mesmos ids, mês e ano da prévia e o resumo dela {DescricaoFerramenta.ResumoSemAlteracao}: se o vínculo recalculado não tiver esse resumo, nada é gravado. {DescricaoFerramenta.GravacaoPrevista} O aviso de que o vínculo já tinha sido desfeito faz parte do resumo. Ao gravar a compra do cartão, registra também os outros estornos das faturas importadas que esperavam a cobrança, e as despesas deles ficam estornadas, sem aparecer no resumo. Devolve a transação, a despesa como fica (paga pela saída da conta, pendente com o valor cobrado pela compra do cartão, paga quando a fatura da compra já foi paga, ou estornada quando a fatura já devolveu a compra), o valor previsto e o resumo, ou o erro.")]
    public static async Task<VinculoParaModelo> Confirmar(
        VinculoParaModeloService vinculo,
        IUnitOfWork unitOfWork,
        [Description($"O resumo devolvido por {Tools.PreverVinculo}, {DescricaoFerramenta.ResumoSemAlteracao}.")] string resumo,
        [Description("O id da transação, o mesmo da prévia.")] Guid idTransacao,
        [Description("O id da despesa, o mesmo da prévia.")] Guid idDespesa,
        [Description("O mês da despesa, o mesmo da prévia.")] int mes,
        [Description("O ano do mês da despesa, o mesmo da prévia.")] int ano,
        CancellationToken cancellationToken)
    {
        VinculoParaModelo confirmado = await vinculo.ConfirmarAsync(idTransacao, idDespesa, mes, ano, resumo, cancellationToken);

        if (confirmado.EhSucesso)
            await unitOfWork.CommitAsync(cancellationToken);

        return confirmado;
    }
}
