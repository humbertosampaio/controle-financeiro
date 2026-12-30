using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using System.Text.Json.Nodes;

namespace ControleFinanceiro.Mcp.Tests.Infraestrutura;

/// <summary>
/// Chama as ferramentas como o modelo chamaria: as de leitura só com o mês e o ano, as do vínculo com os ids e o mês da
/// despesa, e as do pagamento da fatura com os ids e o mês de vencimento.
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

        public ValueTask<CallToolResult> PreverVinculoAsync(IdTransacao idTransacao, IdDespesa idDespesa, MesReferencia mesDespesa) =>
            clienteMcp.PreverVinculoAsync(idTransacao, idDespesa, mesDespesa.Mes, mesDespesa.Ano);

        /// <summary>Como a outra, com um mês que pode não existir.</summary>
        public ValueTask<CallToolResult> PreverVinculoAsync(IdTransacao idTransacao, IdDespesa idDespesa, int mes, int ano)
        {
            return clienteMcp.CallToolAsync(
                Tools.PreverVinculo,
                new Dictionary<string, object?>
                {
                    ["idTransacao"] = idTransacao.Value,
                    ["idDespesa"] = idDespesa.Value,
                    ["mes"] = mes,
                    ["ano"] = ano,
                });
        }

        /// <summary>Chama a prévia com o mês da própria despesa.</summary>
        public ValueTask<CallToolResult> PreverVinculoAsync(Transacao transacao, Despesa despesa) =>
            clienteMcp.PreverVinculoAsync(transacao.Id, despesa.Id, ObterMes(despesa));

        /// <summary>Chama a prévia como o modelo a chama quando o usuário pede para refazer o vínculo que desfez.</summary>
        public ValueTask<CallToolResult> PreverRefazendoVinculoDesfeitoAsync(Transacao transacao, Despesa despesa)
        {
            return clienteMcp.CallToolAsync(
                Tools.PreverVinculo,
                new Dictionary<string, object?>
                {
                    ["idTransacao"] = transacao.Id.Value,
                    ["idDespesa"] = despesa.Id.Value,
                    ["mes"] = ObterMes(despesa).Mes,
                    ["ano"] = ObterMes(despesa).Ano,
                    [Tools.Parametros.RefazerVinculoDesfeito] = true,
                });
        }

        /// <summary>Chama a confirmação como o cliente a envia depois que o usuário aprova a chamada.</summary>
        public ValueTask<CallToolResult> ConfirmarVinculoAsync(
            IdTransacao idTransacao,
            IdDespesa idDespesa,
            MesReferencia mesDespesa,
            string resumo)
        {
            return clienteMcp.CallToolAsync(
                Tools.ConfirmarVinculo,
                new Dictionary<string, object?>
                {
                    ["resumo"] = resumo,
                    ["idTransacao"] = idTransacao.Value,
                    ["idDespesa"] = idDespesa.Value,
                    ["mes"] = mesDespesa.Mes,
                    ["ano"] = mesDespesa.Ano,
                });
        }

        /// <summary>Chama a confirmação com o mês da própria despesa.</summary>
        public ValueTask<CallToolResult> ConfirmarVinculoAsync(Transacao transacao, Despesa despesa, string resumo) =>
            clienteMcp.ConfirmarVinculoAsync(transacao.Id, despesa.Id, ObterMes(despesa), resumo);

        /// <summary>Chama a ferramenta do vínculo automático como o código do agente a chama, com os nomes do domínio.</summary>
        public ValueTask<CallToolResult> VincularAutomaticamenteAsync(Transacao transacao, Despesa despesa, string confianca, string[] criterios)
        {
            return clienteMcp.CallToolAsync(
                Tools.VincularAutomaticamente,
                new Dictionary<string, object?>
                {
                    ["idTransacao"] = transacao.Id.Value,
                    ["idDespesa"] = despesa.Id.Value,
                    ["mes"] = ObterMes(despesa).Mes,
                    ["ano"] = ObterMes(despesa).Ano,
                    [Tools.Parametros.Confianca] = confianca,
                    [Tools.Parametros.Criterios] = criterios,
                });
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

        /// <summary>Chama a sincronização como o cliente a envia depois que o usuário aprova a chamada.</summary>
        public ValueTask<CallToolResult> SincronizarOpenFinanceAsync(string inicio = "", string fim = "")
        {
            return clienteMcp.CallToolAsync(
                Tools.SincronizarOpenFinance,
                new Dictionary<string, object?> { ["inicio"] = inicio, ["fim"] = fim });
        }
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

    /// <summary>O mês da despesa que os cenários do vínculo gravam ou preveem, que nunca é parcelada.</summary>
    private static MesReferencia ObterMes(Despesa despesa) => ((DespesaInteira)despesa).MesReferencia;
}
