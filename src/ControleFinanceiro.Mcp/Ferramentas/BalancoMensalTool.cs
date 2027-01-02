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
    [Description("Mostra o balanço de um mês: o que entrou nas contas pelo extrato, o total já pago e o total pendente das despesas do mês (o pendente inclui a despesa fixa prevista e ainda não vinculada e a despesa do cartão cobrada na fatura e ainda não paga, pelo valor cobrado) e o saldo previsto (receita menos pago e pendente). Ficam fora dos dois totais a despesa estornada, cuja compra a fatura devolveu, a parcela cancelada, posterior a uma parcela estornada, e a despesa fixa do cartão ainda sem despesa registrada cuja fatura já foi importada, porque a compra pode já contar como despesa avulsa. Nas entradas, a receita é a soma de rendaEmpresas (o que veio das empresas do usuário), rendimentos (juros e proventos de investimento; a venda de ações pode aparecer aqui) e terceiros (o que não foi reconhecido como nenhuma das outras partes, como Pix recebido e reembolso). Não são receita, e ficam fora do saldo: contasProprias (transferência entre contas do próprio usuário), devolucoesAporte (a empresa devolvendo um aporte) e capitalInvestimento (o dinheiro investido que voltou, como no resgate). O total soma as seis partes. A entrada na fatura do cartão, como o estorno, não conta.")]
    public static Task<BalancoMensalParaModelo> Obter(
        LeituraParaModeloService leitura,
        [Description("O mês, de 1 a 12.")] int mes,
        [Description("O ano, com quatro dígitos.")] int ano,
        CancellationToken cancellationToken)
    {
        return leitura.ObterBalancoAsync(mes, ano, cancellationToken);
    }
}
