using ControleFinanceiro.Observabilidade.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Serilog;
using Serilog.Core;

namespace ControleFinanceiro.Observabilidade;

public static class LoggingExtensions
{
    private const string ChaveCaminho = "path";
    private const string PropriedadeIdProcesso = "IdProcesso";

    /// <summary>
    /// Onde o <see cref="AddLogging(IHostApplicationBuilder, Action{LoggerConfiguration})"/> guarda, no builder, o logger do host.
    /// </summary>
    private static readonly object _chaveLogger = new();

    extension(IHostApplicationBuilder builder)
    {
        /// <summary>
        /// Registra o Serilog com os sinks e os níveis da seção <c>Serilog</c> da configuração. O logger nasce antes dos
        /// serviços, para que uma falha na partida também chegue ao arquivo; quem chama encerra com o
        /// <see cref="FecharLogAsync(IHostApplicationBuilder)"/>, que esvazia os sinks assíncronos e em lote. Cada evento leva o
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

            Logger logger = configuracao.CreateLogger();
            builder.Properties[_chaveLogger] = logger;
            builder.Services.AddSerilog(logger);

            return builder;
        }

        /// <summary>
        /// Registra a exceção que terminou o processo. Sai pelo logger do builder porque o host pode não ter subido ou já ter
        /// sido descartado.
        /// </summary>
        public void RegistrarFalhaFatal(Exception excecao, string mensagem) => builder.ObterLogger().Fatal(excecao, mensagem);

        /// <summary>
        /// Fecha só o logger deste host. O <see cref="Log"/> global do Serilog não é usado: com mais de um host no processo,
        /// como as APIs em memória dos testes, ele seria o do último a subir.
        /// </summary>
        public ValueTask FecharLogAsync() => builder.ObterLogger().DisposeAsync();

        private Logger ObterLogger() => (Logger)builder.Properties[_chaveLogger];

        /// <summary>
        /// A chave de ingestão fica numa chave só, <see cref="SeqOptions.ApiKey"/>, que vale também para os traces e as métricas: o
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
            KeyValuePair<string, string?>[] caminhosRelativos = configuracao.GetSection(ConfiguracaoLog.SecaoSinks)
                .AsEnumerable()
                .Where(item => string.Equals(ConfigurationPath.GetSectionKey(item.Key), ChaveCaminho, StringComparison.OrdinalIgnoreCase))
                .Where(item => !string.IsNullOrWhiteSpace(item.Value) && !Path.IsPathFullyQualified(item.Value))
                .ToArray();

            foreach ((string chave, string? caminho) in caminhosRelativos)
                configuracao[chave] = Path.GetFullPath(caminho!, raiz);
        }
    }
}
