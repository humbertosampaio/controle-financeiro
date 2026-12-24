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
    [Description("Lista as despesas fixas (recorrentes) com o valor e o dia em que ocorrem, cada uma com a despesa do mês pedido e o status do pagamento (Pago, Pendente ou Estornado), quando a despesa do mês já foi gerada. A despesa do cartão cobrada na fatura e ainda não paga sai como Pendente, com o valor cobrado; a que teve a compra devolvida na fatura sai como Estornado, com o valor cobrado e devolvido, e não é gasto.")]
    public static Task<DespesasFixasDoMesParaModelo> Listar(
        LeituraParaModeloService leitura,
        [Description("O mês, de 1 a 12.")] int mes,
        [Description("O ano, com quatro dígitos.")] int ano,
        CancellationToken cancellationToken)
    {
        return leitura.ListarDespesasFixasAsync(mes, ano, cancellationToken);
    }
}
