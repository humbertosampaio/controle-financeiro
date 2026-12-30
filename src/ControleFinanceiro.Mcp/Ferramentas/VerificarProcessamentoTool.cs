using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Application.IA.Leituras;
using ControleFinanceiro.Application.IA.Saida;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace ControleFinanceiro.Mcp.Ferramentas;

[McpServerToolType]
internal sealed class VerificarProcessamentoTool
{
    [McpServerTool(Name = Tools.VerificarProcessamento, ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description($"Diz se o worker já tratou o que a importação gravou, como depois de {Tools.SincronizarOpenFinance}: é ele que liga as compras do cartão às despesas fixas, vincula as parcelas, registra os estornos e reconhece as transferências próprias. O campo pendentesSemFalha conta os eventos que ainda não foram tratados nem falharam: baixa sozinho com o worker de pé. O campo pendentesComFalha conta os que falharam ao menos uma vez e continuam sem tratar: o worker tenta de novo e, depois de várias falhas, desiste, então essa contagem pode não zerar sozinha. Com as duas em zero, o worker tratou tudo o que já foi gravado; uma sincronização ainda em andamento pode gravar mais.")]
    public static Task<ProcessamentoEventosParaModelo> Verificar(ProcessamentoEventosParaModeloService processamento, CancellationToken cancellationToken)
    {
        return processamento.VerificarAsync(cancellationToken);
    }
}
