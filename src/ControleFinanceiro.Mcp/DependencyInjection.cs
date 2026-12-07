using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Application.Conciliacao;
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
                .WithTools<VerificarServidorTool>()
                .WithTools<ListarTransacoesTool>()
                .WithTools<ListarDespesasFixasTool>()
                .WithTools<BalancoMensalTool>()
                .WithTools<ListarCartoesTool>()
                .WithTools<ListarCandidatosPagamentoFaturaTool>()
                .WithTools<ListarTransacoesSemVinculoTool>()
                .WithTools<ListarDespesasPendentesTool>()
                .ComFerramentasPrevia();

            if (modoAvaliacao)
                servidor.WithTools<ListarVinculosConciliadosTool>();
            else
                servidor.ComFerramentasConfirmacao();

            return services
                .AddTransient<IUsuarioAtual, UsuarioAtualConfigurado>()
                .AddSingleton(TimeProvider.System);
        }
    }

    extension(IMcpServerBuilder servidor)
    {
        /// <summary>As ferramentas que mostram, sem gravar, o que a confirmação gravaria.</summary>
        private IMcpServerBuilder ComFerramentasPrevia()
        {
            return servidor
                .WithTools<PreverVinculoTool>()
                .WithTools<PreverPagamentoFaturaTool>()
                .WithTools<PreverImportacaoC6ContaCsvTool>()
                .WithTools<PreverImportacaoMercadoPagoContaCsvTool>()
                .WithTools<PreverImportacaoC6CartaoCsvTool>()
                .WithTools<PreverImportacaoMercadoPagoCartaoCsvTool>();
        }

        /// <summary>As ferramentas que gravam, depois que o usuário aprova o resumo da prévia no cliente.</summary>
        private IMcpServerBuilder ComFerramentasConfirmacao()
        {
            return servidor
                .WithTools<ConfirmarVinculoTool>()
                .WithTools<ConfirmarPagamentoFaturaTool>()
                .WithTools<ConfirmarImportacaoC6ContaCsvTool>()
                .WithTools<ConfirmarImportacaoMercadoPagoContaCsvTool>()
                .WithTools<ConfirmarImportacaoC6CartaoCsvTool>()
                .WithTools<ConfirmarImportacaoMercadoPagoCartaoCsvTool>();
        }
    }
}
