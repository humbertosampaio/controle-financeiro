using ControleFinanceiro.Observabilidade.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Serilog;

namespace ControleFinanceiro.Observabilidade;

public static class LoggingExtensions
{
    private const string SecaoSinks = "Serilog:WriteTo";
    private const string ChaveCaminho = "path";
    private const string PropriedadeIdProcesso = "IdProcesso";

    extension(IHostApplicationBuilder builder)
    {
        /// <summary>
        /// Registra o Serilog com os sinks e os níveis da seção <c>Serilog</c> da configuração. O logger nasce antes dos
        /// serviços, para que uma falha na partida também chegue ao arquivo; quem chama encerra com
        /// <see cref="Log.CloseAndFlushAsync"/>, que esvazia os sinks assíncronos e em lote. Cada evento leva o
        /// <c>IdProcesso</c>: o servidor MCP pode estar no ar mais de uma vez ao mesmo tempo (Claude Code, Claude Desktop e
        /// o agente).
        /// </summary>
        /// <param name="configurar">O que a configuração não diz, como um sink que só existe com uma variável do ambiente.</param>
        public IHostApplicationBuilder AddLogging(Action<LoggerConfiguration>? configurar = null)
        {
            AncorarCaminhosRelativos(builder.Configuration, builder.Environment.ContentRootPath);
            CopiarApiKeySeq(builder.Configuration);

            LoggerConfiguration configuracao = new LoggerConfiguration()
                .ReadFrom.Configuration(builder.Configuration)
                .Enrich.WithProperty(PropriedadeIdProcesso, Environment.ProcessId);
            configurar?.Invoke(configuracao);

            Log.Logger = configuracao.CreateLogger();
            builder.Services.AddSerilog();

            return builder;
        }

        /// <summary>
        /// A chave de ingestão fica numa chave só, <see cref="SeqOptions.ApiKey"/>, que vale também para os traces: o
        /// sink a recebe por cópia, porque a configuração do Serilog não referencia outra chave. Sem ela, o sink fica sem
        /// chave, mesmo que <see cref="ChavesSinkSeq.ApiKey"/> tenha sido gravada à parte. Sem o sink, nada é
        /// copiado: a chave sozinha viraria um sink sem nome.
        /// </summary>
        private static void CopiarApiKeySeq(IConfiguration configuracao)
        {
            if (configuracao.GetSection(ChavesSinkSeq.SecaoSink).Exists())
                configuracao[ChavesSinkSeq.ApiKey] = configuracao.GetSection(SeqOptions.Secao).Get<SeqOptions>()?.ApiKey;
        }

        /// <summary>
        /// O sink resolve um caminho relativo pelo diretório de trabalho, que é escolha de quem inicia o processo: aqui ele
        /// passa a partir da raiz do conteúdo, a pasta do host. Um caminho absoluto fica como está. O <c>%VAR%</c> de um
        /// caminho relativo não é expandido antes da âncora, e por isso não é aceito nele.
        /// </summary>
        private static void AncorarCaminhosRelativos(IConfiguration configuracao, string raiz)
        {
            KeyValuePair<string, string?>[] caminhosRelativos = configuracao.GetSection(SecaoSinks)
                .AsEnumerable()
                .Where(item => string.Equals(ConfigurationPath.GetSectionKey(item.Key), ChaveCaminho, StringComparison.OrdinalIgnoreCase))
                .Where(item => !string.IsNullOrWhiteSpace(item.Value) && !Path.IsPathFullyQualified(item.Value))
                .ToArray();

            foreach ((string chave, string? caminho) in caminhosRelativos)
                configuracao[chave] = Path.GetFullPath(caminho!, raiz);
        }
    }
}
