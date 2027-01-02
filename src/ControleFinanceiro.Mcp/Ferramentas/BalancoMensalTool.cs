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
    [Description("Mostra o balanço de um mês: o que entrou nas contas pelo extrato, a receita que ainda se espera, o total já pago e o total pendente das despesas do mês (o pendente inclui a despesa fixa prevista e ainda não vinculada e a despesa do cartão cobrada na fatura e ainda não paga, pelo valor cobrado) e o saldo previsto (receita mais receitaAReceber, menos pago e pendente). Ficam fora dos dois totais a despesa estornada, cuja compra a fatura devolveu, a parcela cancelada, posterior a uma parcela estornada, e a despesa fixa do cartão ainda sem despesa registrada cuja fatura já foi importada, porque a compra pode já contar como despesa avulsa. Nas entradas, receita é a soma de rendaEmpresas (o que veio das empresas do usuário), rendimentos (juros e proventos de investimento; a venda de ações pode aparecer aqui) e terceiros (o que não foi reconhecido como nenhuma das outras partes, como Pix recebido e reembolso; o investimento que o banco não identifica também cai aqui). Não são receita, e ficam fora do saldo: contasProprias (transferência entre contas do próprio usuário), devolucoesAporte (a empresa devolvendo um aporte) e capitalInvestimento (o dinheiro investido que voltou, como no resgate). O total soma as seis partes. A entrada na fatura do cartão, como o estorno, não conta. A receitaAReceber é uma estimativa, só de rendaEmpresas e rendimentos: o que falta para cada um chegar à mediana dos 3 meses anteriores ao corrente que possuem extrato. Ela é zero nos meses passados, quando os dois já chegaram à mediana e quando nenhum dos 3 meses possui extrato.")]
    public static Task<BalancoMensalParaModelo> Obter(
        LeituraParaModeloService leitura,
        [Description("O mês, de 1 a 12.")] int mes,
        [Description("O ano, com quatro dígitos.")] int ano,
        CancellationToken cancellationToken)
    {
        return leitura.ObterBalancoAsync(mes, ano, cancellationToken);
    }
}
