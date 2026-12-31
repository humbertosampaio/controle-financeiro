using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Application.IA.Leituras;
using ControleFinanceiro.Application.IA.Saida;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace ControleFinanceiro.Mcp.Ferramentas;

[McpServerToolType]
internal sealed class ListarTransacoesSemVinculoTool
{
    [McpServerTool(Name = Tools.ListarTransacoesSemVinculo, ReadOnly = true)]
    [Description($"Lista as saídas de um mês, das contas e dos cartões, que ainda não pagaram nem cobraram nenhuma despesa, em ordem de data: id, data, valor (negativo), descrição e contraparte. Ficam de fora as entradas, as saídas que pagaram uma fatura, as de transferências entre contas do próprio usuário e os aportes nas empresas dele. Cada uma pode ser vinculada a uma despesa pela {Tools.PreverVinculo}.")]
    public static Task<TransacoesDoMesParaModelo> Listar(
        ConciliacaoParaModeloService conciliacao,
        [Description("O mês, de 1 a 12.")] int mes,
        [Description("O ano, com quatro dígitos.")] int ano,
        CancellationToken cancellationToken)
    {
        return conciliacao.ListarTransacoesSemVinculoAsync(mes, ano, cancellationToken);
    }
}
