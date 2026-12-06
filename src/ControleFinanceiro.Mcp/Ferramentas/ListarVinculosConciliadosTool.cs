using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Application.IA.Leituras;
using ControleFinanceiro.Application.IA.Saida;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace ControleFinanceiro.Mcp.Ferramentas;

/// <summary>Só no modo de avaliação do servidor: o agente a chama, e o resultado nunca vai ao modelo.</summary>
[McpServerToolType]
internal sealed class ListarVinculosConciliadosTool
{
    [McpServerTool(Name = Tools.ListarVinculosConciliados, ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description($"O gabarito da avaliação do agente de conciliação: os vínculos que a conciliação gravou no mês entre as saídas e as despesas previstas pelas recorrentes, só com ids e marcas. Não serve à conciliação: as saídas e as despesas a vincular vêm da {Tools.ListarTransacoesSemVinculo} e da {Tools.ListarDespesasPendentes}.")]
    public static Task<VinculosConciliadosDoMesParaModelo> Listar(
        GabaritoConciliacaoParaModeloService gabarito,
        [Description("O ano, com quatro dígitos.")] int ano,
        [Description("O mês, de 1 a 12.")] int mes,
        CancellationToken cancellationToken)
    {
        return gabarito.ListarAsync(ano, mes, cancellationToken);
    }
}
