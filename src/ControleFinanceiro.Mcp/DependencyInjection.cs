using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Mcp.Autenticacao;
using ControleFinanceiro.Mcp.Ferramentas;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ControleFinanceiro.Mcp;

public static class DependencyInjection
{
    /// <summary>
    /// As opções com que o retorno das ferramentas vai ao modelo: as do SDK do MCP, sem as propriedades nulas. Desde a
    /// 2.4.1, as opções padrão do SDK escrevem os nulos, e o envelope de falha levaria os campos vazios junto do erro.
    /// </summary>
    private static readonly JsonSerializerOptions _opcoesSaidaModelo = new(McpJsonUtilities.DefaultOptions)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    extension(IServiceCollection services)
    {
        /// <summary>Registra o servidor MCP, as ferramentas, uma a uma, e o usuário atual configurado.</summary>
        public IServiceCollection AddMcp()
        {
            services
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
                .ComFerramentasPrevia()
                .ComFerramentasConfirmacao();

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
            return servidor.WithTools<TFerramenta>(_opcoesSaidaModelo);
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
