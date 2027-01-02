using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Application.IA.Escritas;
using ControleFinanceiro.Application.IA.Saida;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace ControleFinanceiro.Mcp.Ferramentas;

/// <summary>
/// Grava o pagamento da fatura que o usuário aprovou no cliente, como a <see cref="ConfirmarVinculoTool"/>: a meta pede
/// ao cliente a aprovação do usuário em toda chamada, e o resumo vem primeiro nos argumentos para ser o que ele lê
/// primeiro no pedido.
/// </summary>
[McpServerToolType]
internal sealed class ConfirmarPagamentoFaturaTool
{
    [McpServerTool(Name = Tools.ConfirmarPagamentoFatura, ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
    [McpMeta(MetaFerramenta.ExigeInteracaoUsuario, true)]
    [Description($"Grava o pagamento da fatura do cartão por uma saída da conta, depois de {Tools.PreverPagamentoFatura}. O usuário aprova a chamada no cliente, lendo o resumo; sem a aprovação, nada é gravado. Use os mesmos argumentos da prévia e o resumo dela {DescricaoFerramenta.ResumoSemAlteracao}: se o pagamento recalculado não tiver esse resumo, por exemplo porque uma cobrança ou um estorno chegou depois da prévia, nada é gravado. O aviso dos estornos sem cobrança faz parte do resumo. Confirmar de novo o mesmo pagamento não registra outro: só inclui nele os cartões que entraram na fatura depois. Devolve a saída, as despesas que ela paga na fatura, o total e o resumo, ou o erro.")]
    public static async Task<PagamentoFaturaParaModelo> Confirmar(
        PagamentoFaturaParaModeloService pagamento,
        IUnitOfWork unitOfWork,
        [Description($"O resumo devolvido por {Tools.PreverPagamentoFatura}, {DescricaoFerramenta.ResumoSemAlteracao}.")] string resumo,
        [Description("O id da transação, o mesmo da prévia.")] Guid idTransacao,
        [Description("O id do cartão, o mesmo da prévia.")] Guid idCartao,
        [Description("O mês do vencimento, o mesmo da prévia.")] int mes,
        [Description("O ano do vencimento, o mesmo da prévia.")] int ano,
        CancellationToken cancellationToken)
    {
        PagamentoFaturaParaModelo confirmado = await pagamento.ConfirmarAsync(idTransacao, idCartao, mes, ano, resumo, cancellationToken);

        if (confirmado.EhSucesso)
            await unitOfWork.CommitAsync(cancellationToken);

        return confirmado;
    }
}
