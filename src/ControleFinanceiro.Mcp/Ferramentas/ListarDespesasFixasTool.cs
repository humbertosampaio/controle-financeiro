using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Application.IA.Leituras;
using ControleFinanceiro.Application.IA.Saida;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace ControleFinanceiro.Mcp.Ferramentas;

[McpServerToolType]
internal sealed class ListarDespesasFixasTool
{
    [McpServerTool(Name = Tools.ListarDespesasFixas, ReadOnly = true)]
    [Description("Lista as despesas fixas (recorrentes) com o valor e o dia em que ocorrem, cada uma com a despesa do mês pedido e o status do pagamento (Pago, Pendente ou Estornado), quando ela tem uma. A despesa fixa que só começa depois do mês pedido não aparece, a não ser que tenha despesa nele. Sem despesa do mês, o campo faturaFoiImportada verdadeiro diz que a fatura do cartão que vence no mês já foi importada e nenhuma compra dela está ligada à despesa fixa. Gerar as despesas do mês não cria outra despesa, mas liga a compra, se houver uma sem dúvida; se o mês já foi gerado, o usuário confere se houve a compra. Sem despesa do mês e sem esse campo, a despesa ainda não foi gerada. A despesa do cartão cobrada na fatura e ainda não paga sai como Pendente, com o valor cobrado; a que teve a compra devolvida na fatura sai como Estornado, com o valor cobrado e devolvido, e não é gasto.")]
    public static Task<DespesasFixasDoMesParaModelo> Listar(
        LeituraParaModeloService leitura,
        [Description("O mês, de 1 a 12.")] int mes,
        [Description("O ano, com quatro dígitos.")] int ano,
        CancellationToken cancellationToken)
    {
        return leitura.ListarDespesasFixasAsync(mes, ano, cancellationToken);
    }
}
