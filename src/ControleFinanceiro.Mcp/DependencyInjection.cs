using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Mcp.Autenticacao;
using ControleFinanceiro.Mcp.Ferramentas;
using Microsoft.Extensions.DependencyInjection;

namespace ControleFinanceiro.Mcp;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        /// <summary>Registra o servidor MCP, as ferramentas, uma a uma, e o usuário atual configurado.</summary>
        public IServiceCollection AddMcp()
        {
            services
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
                .ComFerramentasPrevia()
                .ComFerramentasConfirmacao();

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
