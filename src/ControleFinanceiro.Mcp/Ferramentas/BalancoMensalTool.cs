using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Application.IA.Leituras;
using ControleFinanceiro.Application.IA.Saida;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace ControleFinanceiro.Mcp.Ferramentas;

[McpServerToolType]
internal sealed class BalancoMensalTool
{
    [McpServerTool(Name = Tools.BalancoMensal, ReadOnly = true)]
    [Description("Mostra o balanço de um mês: a renda líquida atual, o total já pago e o total pendente das despesas do mês (o pendente inclui a despesa do cartão cobrada na fatura e ainda não paga, pelo valor cobrado) e o saldo previsto (renda líquida menos pago e pendente). Ficam fora dos dois totais a despesa estornada, cuja compra a fatura devolveu, e a parcela cancelada, posterior a uma parcela estornada. A renda é a de hoje, também para meses passados.")]
    public static Task<BalancoMensalParaModelo> Obter(
        LeituraParaModeloService leitura,
        [Description("O mês, de 1 a 12.")] int mes,
        [Description("O ano, com quatro dígitos.")] int ano,
        CancellationToken cancellationToken)
    {
        return leitura.ObterBalancoAsync(mes, ano, cancellationToken);
    }
}
