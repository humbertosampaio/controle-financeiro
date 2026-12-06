using ControleFinanceiro.Agente.Conversa;
using ControleFinanceiro.Domain.Sugestoes;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ControleFinanceiro.Agente.Cli;

/// <summary>
/// As linhas JSON da saída: uma por sugestão aceita e o relato na última (JSON Lines). O stdout é só delas; o log e os
/// erros vão ao stderr.
/// </summary>
public static class SaidaConsole
{
    /// <summary>As chaves das linhas, que quem lê a saída (a medição da taxa de acerto) usa.</summary>
    public static class Campos
    {
        public const string Tipo = "tipo";
        public const string IdTransacao = "idTransacao";
        public const string IdDespesa = "idDespesa";
        public const string Confianca = "confianca";
        public const string Criterios = "criterios";
        public const string Motivo = "motivo";
        public const string Aceitas = "aceitas";
        public const string SemSugestao = "semSugestao";
        public const string NaoAvaliadas = "naoAvaliadas";
        public const string TokensEntrada = "tokensEntrada";
        public const string TokensSaida = "tokensSaida";
    }

    /// <summary>Os valores do <see cref="Campos.Tipo"/>, que dizem o que a linha traz.</summary>
    public static class Tipos
    {
        public const string Sugestao = "sugestao";
        public const string Relato = "relato";
    }

    /// <summary>Sem escapar os acentos do motivo: a saída é lida por gente e por script, e não vai a uma página.</summary>
    private static readonly JsonSerializerOptions _opcoes = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static string Linha(SugestaoVinculo sugestao)
    {
        JsonNode[] criterios = sugestao.Criterios
            .OrderBy(criterio => criterio.Value)
            .Select(criterio => (JsonNode)criterio.Name)
            .ToArray();

        JsonObject linha = new()
        {
            [Campos.Tipo] = Tipos.Sugestao,
            [Campos.IdTransacao] = sugestao.IdTransacao.Value,
            [Campos.IdDespesa] = sugestao.IdDespesa.Value,
            [Campos.Confianca] = sugestao.Confianca.Name,
            [Campos.Criterios] = new JsonArray(criterios),
            [Campos.Motivo] = (string)sugestao.Motivo,
        };

        return linha.ToJsonString(_opcoes);
    }

    public static string Linha(RelatoConciliacao relato)
    {
        JsonNode[] semSugestao = relato.SemSugestao
            .Select(transacao => (JsonNode)new JsonObject
            {
                [Campos.IdTransacao] = transacao.IdTransacao.Value,
                [Campos.Motivo] = (string)transacao.Motivo,
            })
            .ToArray();

        JsonObject linha = new()
        {
            [Campos.Tipo] = Tipos.Relato,
            [Campos.Aceitas] = relato.QuantidadeAceitas,
            [Campos.SemSugestao] = new JsonArray(semSugestao),
            [Campos.NaoAvaliadas] = new JsonArray(relato.NaoAvaliadas.Select(id => (JsonNode)id.Value).ToArray()),
            [Campos.TokensEntrada] = relato.Uso.Entrada,
            [Campos.TokensSaida] = relato.Uso.Saida,
        };

        return linha.ToJsonString(_opcoes);
    }
}
