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
        /// vem do <c>AddApplication</c>, pela mesma flag.
        /// </summary>
        public IServiceCollection AddMcp(bool modoAvaliacao)
        {
            IMcpServerBuilder servidor = services
                .AddMcpServer()
                .WithStdioServerTransport()
                .ComFerramenta<VerificarServidorTool>()
                .ComFerramenta<ListarTransacoesTool>()
                .ComFerramenta<ListarDespesasFixasTool>()
                .ComFerramenta<BalancoMensalTool>()
                .ComFerramenta<ListarCartoesTool>()
                .ComFerramenta<ListarCandidatosPagamentoFaturaTool>()
                .ComFerramenta<ListarTransacoesSemVinculoTool>()
                .ComFerramenta<ListarDespesasPendentesTool>()
                .ComFerramentasPrevia();

            if (modoAvaliacao)
                servidor.ComFerramenta<ListarVinculosConciliadosTool>();
            else
                servidor.ComFerramentasConfirmacao();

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
                .ComFerramenta<PreverPagamentoFaturaTool>()
                .ComFerramenta<PreverImportacaoC6ContaCsvTool>()
                .ComFerramenta<PreverImportacaoMercadoPagoContaCsvTool>()
                .ComFerramenta<PreverImportacaoC6CartaoCsvTool>()
                .ComFerramenta<PreverImportacaoMercadoPagoCartaoCsvTool>();
        }

        /// <summary>As ferramentas que gravam, depois que o usuário aprova o resumo da prévia no cliente.</summary>
        private IMcpServerBuilder ComFerramentasConfirmacao()
        {
            return servidor
                .ComFerramenta<ConfirmarVinculoTool>()
                .ComFerramenta<ConfirmarPagamentoFaturaTool>()
                .ComFerramenta<ConfirmarImportacaoC6ContaCsvTool>()
                .ComFerramenta<ConfirmarImportacaoMercadoPagoContaCsvTool>()
                .ComFerramenta<ConfirmarImportacaoC6CartaoCsvTool>()
                .ComFerramenta<ConfirmarImportacaoMercadoPagoCartaoCsvTool>();
        }
    }
}
