using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Application.IA.Escritas;
using ControleFinanceiro.Application.IA.Saida;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace ControleFinanceiro.Mcp.Ferramentas;

/// <summary>
/// Sincroniza o Open Finance numa chamada só, sem prévia, que o usuário aprova no cliente pela meta, lendo o período.
/// É a única ferramenta que chama uma fonte externa, a Pluggy.
/// </summary>
[McpServerToolType]
internal sealed class SincronizarOpenFinanceTool
{
    [McpServerTool(Name = Tools.SincronizarOpenFinance, ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = true)]
    [McpMeta(MetaFerramenta.ExigeInteracaoUsuario, true)]
    [Description($"Sincroniza o Open Finance: lê todas as conexões da Pluggy, grava o extrato de cada conta e as faturas fechadas novas de cada cartão. O usuário aprova a chamada no cliente; sem a aprovação, nada é gravado. É idempotente: o que já foi gravado não se repete. Devolve, por conexão, as contas e os cartões com as contagens, os períodos e os vencimentos, os avisos (o da fatura que não fecha com o total cobrado pelo banco traz esse total e quanto falta ou sobra) e, de cada conta ou fatura recusada, só o código da recusa; ou o erro. O dado novo chega da Pluggy no máximo uma vez por dia: chame só quando o usuário pedir a sincronização.")]
    public static Task<SincronizacaoParaModelo> Sincronizar(
        SincronizacaoParaModeloService sincronizacao,
        [Description("O início do período, no formato AAAA-MM-DD, junto com o fim; pode ser qualquer data passada, também antes dos 12 meses do período padrão, para trazer o histórico que a Pluggy guarda; vazio, junto com o fim, para o período padrão de cada conta e cartão.")] string inicio = "",
        [Description("O fim do período, até hoje, no formato AAAA-MM-DD, junto com o início; vazio, junto com o início, para o período padrão de cada conta e cartão.")] string fim = "",
        CancellationToken cancellationToken = default)
    {
        return sincronizacao.SincronizarAsync(inicio, fim, cancellationToken);
    }
}
