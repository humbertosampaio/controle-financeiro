using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Application.IA.Escritas;
using ControleFinanceiro.Application.IA.Saida;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace ControleFinanceiro.Mcp.Ferramentas;

[McpServerToolType]
internal sealed class PreverPagamentoFaturaTool
{
    [McpServerTool(Name = Tools.PreverPagamentoFatura, ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description($"Mostra, sem gravar, como fica o pagamento da fatura do cartão por uma saída da conta, pelo id da saída de {Tools.ListarTransacoes}, pelo id de um cartão da fatura de {Tools.ListarCartoes} e pelo mês em que a fatura vence. A fatura precisa ter sido importada. A saída paga as despesas já cobradas de todos os cartões da mesma fatura nesse mês, com o valor cobrado, e também as que forem cobradas depois; a despesa estornada, cuja compra a fatura devolveu, não é paga nem entra no total. O resumo avisa quando a fatura tem estornos sem cobrança, que o total não desconta. Devolve a saída, as despesas que ela paga na fatura, que podem ser nenhuma, o total e o resumo, ou o erro. Nada é gravado: {DescricaoFerramenta.MostrarResumo}, e, se ele quiser o pagamento, chame {Tools.ConfirmarPagamentoFatura} com os mesmos argumentos e o resumo {DescricaoFerramenta.ResumoSemAlteracao}.")]
    public static Task<PagamentoFaturaParaModelo> Prever(
        PagamentoFaturaParaModeloService pagamento,
        [Description("O id da transação, uma saída da conta.")] Guid idTransacao,
        [Description("O id de um cartão da fatura.")] Guid idCartao,
        [Description("O mês em que a fatura vence, de 1 a 12.")] int mes,
        [Description("O ano em que a fatura vence, com quatro dígitos.")] int ano,
        CancellationToken cancellationToken)
    {
        return pagamento.PreverAsync(idTransacao, idCartao, mes, ano, cancellationToken);
    }
}
