using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Application.IA.Leituras;
using ControleFinanceiro.Application.IA.Saida;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace ControleFinanceiro.Mcp.Ferramentas;

[McpServerToolType]
internal sealed class ListarDespesasPendentesTool
{
    [McpServerTool(Name = Tools.ListarDespesasPendentes, ReadOnly = true)]
    [Description($"Lista as despesas de um mês, de qualquer tipo, ainda pendentes e sem transação vinculada, cada uma com o beneficiário: o nome e os aliases, que são o texto com que ele aparece na descrição das transações. A despesa do cartão já cobrada por uma compra fica de fora. O id da despesa é o que a {Tools.PreverVinculo} recebe.")]
    public static Task<DespesasPendentesDoMesParaModelo> Listar(
        ConciliacaoParaModeloService conciliacao,
        [Description("O mês, de 1 a 12.")] int mes,
        [Description("O ano, com quatro dígitos.")] int ano,
        CancellationToken cancellationToken)
    {
        return conciliacao.ListarDespesasPendentesAsync(mes, ano, cancellationToken);
    }
}
