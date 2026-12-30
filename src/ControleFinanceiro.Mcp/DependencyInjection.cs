using ControleFinanceiro.Application;
using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Application.Conciliacao;
using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Mcp.Autenticacao;
using ControleFinanceiro.Mcp.Ferramentas;
using Microsoft.Extensions.DependencyInjection;

namespace ControleFinanceiro.Mcp;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Registra o servidor MCP, as ferramentas, uma a uma, e o usuário atual configurado. No modo de avaliação
        /// (<see cref="ModoAvaliacao"/>), o servidor não tem nenhuma ferramenta que grave; a visão reaberta da conciliação
        /// vem do <c>AddApplication</c>, pela mesma flag. Fora dele, a <see cref="Features.VinculoAutomatico"/> acrescenta a
        /// ferramenta que grava as sugestões do agente.
        /// </summary>
        public IServiceCollection AddMcp(bool modoAvaliacao, bool vinculoAutomatico)
        {
            IMcpServerBuilder servidor = services
                .AddMcpServer()
                .WithStdioServerTransport()
                .ComFerramenta<VerificarServidorTool>()
                .ComFerramenta<VerificarProcessamentoTool>()
                .ComFerramenta<ListarTransacoesTool>()
                .ComFerramenta<ListarDespesasFixasTool>()
                .ComFerramenta<BalancoMensalTool>()
                .ComFerramenta<ListarCartoesTool>()
                .ComFerramenta<ListarCandidatosPagamentoFaturaTool>()
                .ComFerramenta<ListarTransacoesSemVinculoTool>()
                .ComFerramenta<ListarDespesasPendentesTool>()
                .ComFerramentasPrevia();

            if (modoAvaliacao)
                servidor.ComFerramenta<ListarVinculosConfirmadosTool>();
            else
                servidor.ComFerramentasQueGravam(vinculoAutomatico);

            return services
                .AddTransient<IUsuarioAtual, UsuarioAtualConfigurado>()
                .AddSingleton(TimeProvider.System);
        }
    }

    extension(IMcpServerBuilder servidor)
    {
        /// <summary>Registra a ferramenta com as opções que omitem os nulos do retorno ao modelo.</summary>
        private IMcpServerBuilder ComFerramenta<TFerramenta>()
        {
            return servidor.WithTools<TFerramenta>(SerializacaoModelo.Opcoes);
        }

        /// <summary>As ferramentas que mostram, sem gravar, o que a confirmação gravaria.</summary>
        private IMcpServerBuilder ComFerramentasPrevia()
        {
            return servidor
                .ComFerramenta<PreverVinculoTool>()
                .ComFerramenta<PreverPagamentoFaturaTool>();
        }

        /// <summary>
        /// As ferramentas que gravam, cada chamada aprovada pelo usuário no cliente: as confirmações, depois da prévia, e
        /// a sincronização do Open Finance. A do vínculo automático, que o agente chama sem perguntar, só entra com a flag.
        /// </summary>
        private IMcpServerBuilder ComFerramentasQueGravam(bool vinculoAutomatico)
        {
            if (vinculoAutomatico)
                servidor.ComFerramenta<VincularAutomaticamenteTool>();

            return servidor
                .ComFerramenta<ConfirmarVinculoTool>()
                .ComFerramenta<ConfirmarPagamentoFaturaTool>()
                .ComFerramenta<SincronizarOpenFinanceTool>();
        }
    }
}
