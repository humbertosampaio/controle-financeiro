using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using System.Text.Json.Nodes;

namespace ControleFinanceiro.Mcp.Tests.Infraestrutura;

/// <summary>
/// Chama as ferramentas como o modelo chamaria: as de leitura só com o mês e o ano, as do vínculo com os ids, e as do
/// pagamento da fatura com os ids e o mês de vencimento.
/// </summary>
internal static class ClienteMcpExtensions
{
    extension(McpClient clienteMcp)
    {
        public ValueTask<CallToolResult> ChamarDoMesAsync(string ferramenta, int mes, int ano)
        {
            return clienteMcp.CallToolAsync(ferramenta, new Dictionary<string, object?> { ["ano"] = ano, ["mes"] = mes });
        }

        public async Task<McpClientTool> ObterFerramentaAsync(string nome)
        {
            IList<McpClientTool> ferramentas = await clienteMcp.ListToolsAsync();
            return ferramentas.Single(f => f.Name == nome);
        }

        public ValueTask<CallToolResult> PreverVinculoAsync(Guid idTransacao, Guid idDespesa)
        {
            return clienteMcp.CallToolAsync(
                Tools.PreverVinculo,
                new Dictionary<string, object?> { ["idTransacao"] = idTransacao, ["idDespesa"] = idDespesa });
        }

        /// <summary>Chama a confirmação como o cliente a envia depois que o usuário aprova a chamada.</summary>
        public ValueTask<CallToolResult> ConfirmarVinculoAsync(Guid idTransacao, Guid idDespesa, string resumo)
        {
            return clienteMcp.CallToolAsync(
                Tools.ConfirmarVinculo,
                new Dictionary<string, object?> { ["resumo"] = resumo, ["idTransacao"] = idTransacao, ["idDespesa"] = idDespesa });
        }
    }

    extension(McpClient clienteMcp)
    {
        public ValueTask<CallToolResult> ListarCartoesAsync() => clienteMcp.CallToolAsync(Tools.ListarCartoes, new Dictionary<string, object?>());

        public ValueTask<CallToolResult> ListarCandidatosPagamentoFaturaAsync(MesReferencia mesVencimento) =>
            clienteMcp.ChamarDoMesAsync(Tools.ListarCandidatosPagamentoFatura, mesVencimento.Mes, mesVencimento.Ano);

        public ValueTask<CallToolResult> PreverPagamentoFaturaAsync(Guid idTransacao, Guid idCartao, MesReferencia mesVencimento)
        {
            return clienteMcp.CallToolAsync(Tools.PreverPagamentoFatura, ArgumentosDoPagamento(idTransacao, idCartao, mesVencimento));
        }

        /// <summary>Chama a confirmação como o cliente a envia depois que o usuário aprova a chamada, com o resumo primeiro.</summary>
        public ValueTask<CallToolResult> ConfirmarPagamentoFaturaAsync(Guid idTransacao, Guid idCartao, MesReferencia mesVencimento, string resumo)
        {
            Dictionary<string, object?> argumentos = new() { ["resumo"] = resumo };
            foreach ((string nome, object? valor) in ArgumentosDoPagamento(idTransacao, idCartao, mesVencimento))
                argumentos[nome] = valor;

            return clienteMcp.CallToolAsync(Tools.ConfirmarPagamentoFatura, argumentos);
        }
    }

    extension(McpClient clienteMcp)
    {
        /// <summary>
        /// Chama a prévia da fonte só com os argumentos dela. O sufixo e o vencimento vão só na fonte que os pede, com o
        /// valor das fixtures quando nulos.
        /// </summary>
        public ValueTask<CallToolResult> PreverImportacaoAsync(
            FonteImportacao fonte,
            string caminho,
            string? sufixoConta = null,
            string? vencimento = null)
        {
            return clienteMcp.CallToolAsync(_previaPorFonte[fonte], ArgumentosImportacao(fonte, caminho, sufixoConta, vencimento));
        }

        /// <summary>
        /// Chama a confirmação da fonte como o cliente a envia depois que o usuário aprova a chamada, com o resumo
        /// primeiro, pela regra dos argumentos do <see cref="PreverImportacaoAsync(McpClient, FonteImportacao, string, string?, string?)"/>.
        /// </summary>
        public ValueTask<CallToolResult> ConfirmarImportacaoAsync(
            FonteImportacao fonte,
            string resumo,
            string caminho,
            string? sufixoConta = null,
            string? vencimento = null)
        {
            Dictionary<string, object?> argumentos = new() { ["resumo"] = resumo };
            foreach ((string nome, object? valor) in ArgumentosImportacao(fonte, caminho, sufixoConta, vencimento))
                argumentos[nome] = valor;

            return clienteMcp.CallToolAsync(_confirmacaoPorFonte[fonte], argumentos);
        }
    }

    private static readonly Dictionary<FonteImportacao, string> _previaPorFonte = new()
    {
        [FonteImportacao.C6ContaCsv] = Tools.PreverImportacaoC6ContaCsv,
        [FonteImportacao.MercadoPagoContaCsv] = Tools.PreverImportacaoMercadoPagoContaCsv,
        [FonteImportacao.C6CartaoCsv] = Tools.PreverImportacaoC6CartaoCsv,
        [FonteImportacao.MercadoPagoCartaoCsv] = Tools.PreverImportacaoMercadoPagoCartaoCsv,
    };

    private static readonly Dictionary<FonteImportacao, string> _confirmacaoPorFonte = new()
    {
        [FonteImportacao.C6ContaCsv] = Tools.ConfirmarImportacaoC6ContaCsv,
        [FonteImportacao.MercadoPagoContaCsv] = Tools.ConfirmarImportacaoMercadoPagoContaCsv,
        [FonteImportacao.C6CartaoCsv] = Tools.ConfirmarImportacaoC6CartaoCsv,
        [FonteImportacao.MercadoPagoCartaoCsv] = Tools.ConfirmarImportacaoMercadoPagoCartaoCsv,
    };

    private static Dictionary<string, object?> ArgumentosImportacao(
        FonteImportacao fonte,
        string caminho,
        string? sufixoConta,
        string? vencimento)
    {
        Dictionary<string, object?> argumentos = new() { ["caminho"] = caminho };
        if (FonteImportacao.ExtratosContaInformada.Contains(fonte))
            argumentos["sufixoConta"] = sufixoConta ?? ImportacaoDeTeste.SufixoContaMercadoPago;

        if (FonteImportacao.FaturasVencimentoInformado.Contains(fonte))
            argumentos["vencimento"] = vencimento ?? ImportacaoDeTeste.VencimentoFaturaC6;

        return argumentos;
    }

    private static Dictionary<string, object?> ArgumentosDoPagamento(Guid idTransacao, Guid idCartao, MesReferencia mesVencimento)
    {
        return new Dictionary<string, object?>
        {
            ["idTransacao"] = idTransacao,
            ["idCartao"] = idCartao,
            ["ano"] = mesVencimento.Ano,
            ["mes"] = mesVencimento.Mes,
        };
    }

    extension(CallToolResult resultado)
    {
        /// <summary>O texto que o modelo recebe, exatamente como o servidor o escreveu.</summary>
        public string Texto => resultado.Content.OfType<TextContentBlock>().Single().Text;

        public JsonObject Json => JsonNode.Parse(resultado.Texto)!.AsObject();
    }
}
