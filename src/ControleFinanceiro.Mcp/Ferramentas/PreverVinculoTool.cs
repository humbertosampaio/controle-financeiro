using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Application.IA.Escritas;
using ControleFinanceiro.Application.IA.Saida;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace ControleFinanceiro.Mcp.Ferramentas;

[McpServerToolType]
internal sealed class PreverVinculoTool
{
    [McpServerTool(Name = Tools.PreverVinculo, ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description($"Mostra, sem gravar, como fica o vínculo de uma saída a uma despesa, pelos ids de {Tools.ListarTransacoes} e {Tools.ListarDespesasFixas}. A saída da conta paga a despesa sem cartão; a compra do cartão cobra a despesa do crédito, que continua pendente até a fatura ser paga, ou fica estornada (Estornado) quando a mesma fatura já devolveu a compra inteira, e o resumo diz isso, e também se as parcelas seguintes ficam canceladas. Confirmar a compra do cartão registra ainda os outros estornos das faturas importadas que esperavam a cobrança, que o resumo não mostra. Devolve a transação, a despesa como fica (paga, pendente com o valor cobrado, ou estornada), o valor previsto e o resumo do vínculo, ou o erro. O vínculo que o usuário já desfez volta como erro, e só se refaz a pedido dele. Nada é gravado: mostre o resumo ao usuário e, se ele quiser o vínculo, chame {Tools.ConfirmarVinculo} com os mesmos ids e o resumo sem alteração.")]
    public static Task<VinculoParaModelo> Prever(
        VinculoParaModeloService vinculo,
        [Description("O id da transação, uma saída.")] Guid idTransacao,
        [Description("O id da despesa do mês que a transação paga ou cobra.")] Guid idDespesa,
        [Description("Verdadeiro só quando o usuário pediu para refazer um vínculo que ele já desfez; o resumo traz então um aviso.")] bool refazerVinculoDesfeito = false,
        CancellationToken cancellationToken = default)
    {
        return vinculo.PreverAsync(idTransacao, idDespesa, refazerVinculoDesfeito, cancellationToken);
    }
}
