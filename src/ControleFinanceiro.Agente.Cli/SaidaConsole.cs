using ControleFinanceiro.Agente.Avaliacao;
using ControleFinanceiro.Agente.Conversa;
using ControleFinanceiro.Agente.Vinculacao;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Domain.Transacoes;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ControleFinanceiro.Agente.Cli;

/// <summary>
/// As linhas JSON da saída (JSON Lines): na conciliação, uma por sugestão aceita, uma por vínculo gravado e o relato na
/// última; na avaliação, uma por transação avaliada e os agregados do mês depois delas, com os do período na última quando
/// há mais de um mês, sem texto de transação nem de despesa. O stdout é só delas; o log e os erros vão ao stderr.
/// </summary>
public static class SaidaConsole
{
    /// <summary>
    /// As chaves das linhas, que quem lê a saída usa: a medição da taxa de acerto e o
    /// <c>scripts/fechamento-mes/conciliar-mes.mjs</c>, cujos testes têm linhas de exemplo próprias e não falham quando uma
    /// chave ou um <see cref="Tipos"/> muda aqui.
    /// </summary>
    public static class Campos
    {
        public const string Tipo = "tipo";
        public const string Origem = "origem";
        public const string IdTransacao = "idTransacao";
        public const string IdDespesa = "idDespesa";
        public const string Confianca = "confianca";
        public const string Criterios = "criterios";
        public const string Motivo = "motivo";
        public const string Alternativas = "alternativas";
        public const string Aceitas = "aceitas";
        public const string Vinculadas = "vinculadas";
        public const string Pendentes = "pendentes";
        public const string Falha = "falha";
        public const string SemSugestao = "semSugestao";
        public const string NaoAvaliadas = "naoAvaliadas";
        public const string TokensEntrada = "tokensEntrada";
        public const string TokensSaida = "tokensSaida";
        public const string IdDespesaEsperada = "idDespesaEsperada";
        public const string IdDespesaSugerida = "idDespesaSugerida";
        public const string Grupo = "grupo";
        public const string Resultado = "resultado";
        public const string ApenasDocumento = "apenasDocumento";
        public const string TaxaAcerto = "taxaAcerto";
        public const string TaxaAcertoApenasDocumento = "taxaAcertoApenasDocumento";
        public const string ComVinculoNoMes = "comVinculoNoMes";
        public const string SemVinculo = "semVinculo";
        public const string ForaDoMes = "foraDoMes";
        public const string PorConfianca = "porConfianca";
        public const string PorLimiarVinculoAutomatico = "porLimiarVinculoAutomatico";
        public const string LimiaresVinculoAutomatico = "limiaresVinculoAutomatico";
        public const string Meses = "meses";
        public const string Modelo = "modelo";
        public const string TaxaSugestoesErradas = "taxaSugestoesErradas";
        public const string DespesasComTransacaoForaDoMes = "despesasComTransacaoForaDoMes";
        public const string Acerto = "acerto";
        public const string Erro = "erro";
        public const string NaoAvaliada = "naoAvaliada";
        public const string SugestaoIndevida = "sugestaoIndevida";
        public const string Total = "total";
    }

    /// <summary>Os valores do <see cref="Campos.Tipo"/>, que dizem o que a linha traz.</summary>
    public static class Tipos
    {
        public const string Sugestao = "sugestao";
        public const string Vinculo = "vinculo";
        public const string Relato = "relato";
        public const string TransacaoAvaliada = "transacaoAvaliada";
        public const string Avaliacao = "avaliacao";
        public const string AvaliacaoPeriodo = "avaliacaoPeriodo";
    }

    /// <summary>Os valores do <see cref="Campos.Origem"/>, que dizem quem decidiu o vínculo.</summary>
    public static class Origens
    {
        public const string Automatico = "automatico";
        public const string Escolhido = "escolhido";
    }

    /// <summary>Sem escapar os acentos do motivo: a saída é lida por gente e por script, e não vai a uma página.</summary>
    private static readonly JsonSerializerOptions _opcoes = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static string Linha(SugestaoVinculo sugestao)
    {
        JsonNode[] criterios = sugestao.Criterios.Itens
            .Select(criterio => (JsonNode)criterio.Name)
            .ToArray();
        JsonNode[] alternativas = sugestao.Alternativas
            .Select(alternativa => (JsonNode)alternativa.Value)
            .ToArray();

        JsonObject linha = new()
        {
            [Campos.Tipo] = Tipos.Sugestao,
            [Campos.IdTransacao] = sugestao.IdTransacao.Value,
            [Campos.IdDespesa] = sugestao.IdDespesa.Value,
            [Campos.Confianca] = sugestao.Confianca.Name,
            [Campos.Criterios] = new JsonArray(criterios),
            [Campos.Motivo] = (string)sugestao.Motivo,
            [Campos.Alternativas] = new JsonArray(alternativas),
        };

        return linha.ToJsonString(_opcoes);
    }

    public static string Linha(VinculoAutomaticoGravado vinculo) =>
        MontarLinhaVinculo(Origens.Automatico, vinculo.IdTransacao, vinculo.IdDespesa, vinculo.Confianca);

    /// <summary>A chave da confiança fica, com nulo: quem lê a saída não trata a chave ausente.</summary>
    public static string Linha(VinculoEscolhidoGravado vinculo) =>
        MontarLinhaVinculo(Origens.Escolhido, vinculo.IdTransacao, vinculo.IdDespesa, confianca: null);

    public static string Linha(ResultadoConciliacao resultado)
    {
        RelatoConciliacao relato = resultado.Relato;
        JsonNode[] pendentes = resultado.Vinculacao.Pendentes
            .Select(pendente => (JsonNode)new JsonObject
            {
                [Campos.IdTransacao] = pendente.Sugestao.IdTransacao.Value,
                [Campos.IdDespesa] = pendente.Sugestao.IdDespesa.Value,
                [Campos.Falha] = pendente.Falha,
            })
            .ToArray();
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
            [Campos.Aceitas] = relato.Aceitas.Count,
            [Campos.Vinculadas] = resultado.Vinculacao.QuantidadeVinculos,
            [Campos.Pendentes] = new JsonArray(pendentes),
            [Campos.SemSugestao] = new JsonArray(semSugestao),
            [Campos.NaoAvaliadas] = new JsonArray(relato.NaoAvaliadas.Select(id => (JsonNode)id.Value).ToArray()),
            [Campos.TokensEntrada] = relato.Uso.Entrada,
            [Campos.TokensSaida] = relato.Uso.Saida,
        };

        return linha.ToJsonString(_opcoes);
    }

    public static string Linha(TransacaoAvaliada transacao)
    {
        JsonNode[] limiares = transacao.LimiaresVinculoAutomatico
            .Select(limiar => (JsonNode)limiar.Name)
            .ToArray();

        JsonObject linha = new()
        {
            [Campos.Tipo] = Tipos.TransacaoAvaliada,
            [Campos.IdTransacao] = transacao.IdTransacao.Value,
            [Campos.IdDespesaEsperada] = transacao.IdDespesaEsperada?.Value,
            [Campos.IdDespesaSugerida] = transacao.IdDespesaSugerida?.Value,
            [Campos.Confianca] = transacao.Confianca?.Name,
            [Campos.LimiaresVinculoAutomatico] = new JsonArray(limiares),
            [Campos.Grupo] = transacao.Grupo.Name,
            [Campos.Resultado] = transacao.Resultado.Name,
            [Campos.ApenasDocumento] = transacao.ApenasDocumento,
        };

        return linha.ToJsonString(_opcoes);
    }

    /// <summary>Os agregados de um mês ou, com mais de um em <paramref name="meses"/>, os do período inteiro.</summary>
    /// <param name="modelo">O nome do modelo configurado, que diz de quem são os números.</param>
    public static string Linha(RelatorioAvaliacao relatorio, IReadOnlyCollection<MesReferencia> meses, string modelo)
    {
        JsonNode[] mesesAvaliados = meses
            .Select(mes => (JsonNode)mes.ToString())
            .ToArray();

        JsonObject porConfianca = new();
        foreach ((NivelConfianca nivel, ContagemAvaliacao contagem) in relatorio.PorConfianca.OrderBy(parNivel => parNivel.Key))
            porConfianca[nivel.Name] = Contagem(contagem);

        JsonObject porLimiarVinculoAutomatico = new();
        foreach ((NivelConfianca limiar, ContagemAvaliacao contagem) in relatorio.PorLimiarVinculoAutomatico.OrderBy(parLimiar => parLimiar.Key))
        {
            JsonObject contagemLimiarVinculoAutomatico = Contagem(contagem);
            contagemLimiarVinculoAutomatico[Campos.TaxaSugestoesErradas] = contagem.TaxaSugestoesErradas;
            porLimiarVinculoAutomatico[limiar.Name] = contagemLimiarVinculoAutomatico;
        }

        JsonObject linha = new()
        {
            [Campos.Tipo] = meses.Count > 1 ? Tipos.AvaliacaoPeriodo : Tipos.Avaliacao,
            [Campos.Meses] = new JsonArray(mesesAvaliados),
            [Campos.Modelo] = modelo,
            [Campos.TaxaAcerto] = relatorio.TaxaAcerto,
            [Campos.ComVinculoNoMes] = Contagem(relatorio.ComVinculoNoMes),
            [Campos.SemVinculo] = Contagem(relatorio.SemVinculo),
            [Campos.ForaDoMes] = Contagem(relatorio.ForaDoMes),
            [Campos.PorConfianca] = porConfianca,
            [Campos.PorLimiarVinculoAutomatico] = porLimiarVinculoAutomatico,
            [Campos.ApenasDocumento] = Contagem(relatorio.ApenasDocumento),
            [Campos.TaxaAcertoApenasDocumento] = relatorio.ApenasDocumento.TaxaAcerto,
            [Campos.DespesasComTransacaoForaDoMes] = relatorio.QuantidadeDespesasComTransacaoForaDoMes,
            [Campos.TokensEntrada] = relatorio.Uso.Entrada,
            [Campos.TokensSaida] = relatorio.Uso.Saida,
        };

        return linha.ToJsonString(_opcoes);
    }

    private static string MontarLinhaVinculo(string origem, IdTransacao idTransacao, IdDespesa idDespesa, NivelConfianca? confianca)
    {
        JsonObject linha = new()
        {
            [Campos.Tipo] = Tipos.Vinculo,
            [Campos.Origem] = origem,
            [Campos.IdTransacao] = idTransacao.Value,
            [Campos.IdDespesa] = idDespesa.Value,
            [Campos.Confianca] = confianca?.Name,
        };

        return linha.ToJsonString(_opcoes);
    }

    private static JsonObject Contagem(ContagemAvaliacao contagem)
    {
        return new JsonObject
        {
            [Campos.Acerto] = contagem.Acerto,
            [Campos.Erro] = contagem.Erro,
            [Campos.SemSugestao] = contagem.SemSugestao,
            [Campos.NaoAvaliada] = contagem.NaoAvaliada,
            [Campos.SugestaoIndevida] = contagem.SugestaoIndevida,
            [Campos.Total] = contagem.Total,
        };
    }
}
