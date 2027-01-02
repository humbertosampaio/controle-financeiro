using ControleFinanceiro.Tests.Shared.Observabilidade;
using Microsoft.Extensions.Configuration;
using Serilog;
using Serilog.Core;

namespace ControleFinanceiro.Observabilidade.Tests;

/// <summary>
/// Os <c>appsettings</c> dos hosts que mandam o log ao Seq, lidos como o host os lê: o <c>appsettings.json</c> e o
/// <c>appsettings.Development.json</c>, que o host carrega sempre.
/// </summary>
public sealed class AppsettingsHostsTests : IDisposable
{
    private const string ChaveEndpointSeq = "Serilog:WriteTo:Seq:Args:endpoint";
    private const string ChaveEndpointTracesSeq = "OpenTelemetry:Traces:Seq:Endpoint";
    private const string ChaveEndpointMetricasSeq = "OpenTelemetry:Metrics:Seq:Endpoint";
    private const string ChaveCaminhoArquivo = "Serilog:WriteTo:Arquivo:Args:configure:0:Args:path";

    public static readonly TheoryData<string> Hosts = ["Mcp", "Agente.Cli", "WebApi", "Worker"];

    /// <summary>Os hosts com o ServiceDefaults, que mandam os traces e as métricas ao Seq.</summary>
    public static readonly TheoryData<string> HostsServiceDefaults = ["WebApi", "Worker"];

    public static readonly TheoryData<string, string> HostsNomeServico = new()
    {
        { "Mcp", "mcp" },
        { "Agente.Cli", "agente" },
        { "WebApi", "webapi" },
        { "Worker", "worker" },
    };

    private readonly SeqFalso _seq = new();
    private readonly string _pastaLogs = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());

    public void Dispose()
    {
        _seq.Dispose();
        if (Directory.Exists(_pastaLogs))
            Directory.Delete(_pastaLogs, recursive: true);
    }

    [Theory]
    [MemberData(nameof(HostsNomeServico))]
    public async Task ReadFromConfiguration_Deve_MandarAoSeqComONomeServico(string host, string nomeServico)
    {
        IConfiguration configuracaoHost = Configuracao(host);
        Dictionary<string, string?> sobrescritas = new() { [ChaveEndpointSeq] = _seq.UrlLogs };
        // A API e o worker não gravam arquivo: a chave sem o sink viraria um sink sem nome.
        if (configuracaoHost[ChaveCaminhoArquivo] is not null)
            sobrescritas[ChaveCaminhoArquivo] = Path.Combine(_pastaLogs, "log-.log");

        IConfiguration configuracao = new ConfigurationBuilder()
            .AddConfiguration(configuracaoHost)
            .AddInMemoryCollection(sobrescritas)
            .Build();

        await using (Logger logger = new LoggerConfiguration().ReadFrom.Configuration(configuracao).CreateLogger())
            logger.Warning("Aviso do host");

        _seq.Texto.Should().Contain("Aviso do host");
        _seq.RecebeuAtributo("service.name", nomeServico).Should().BeTrue();
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public void Configuracao_Deve_ApontarOEndpointDoSeqParaARotaDeLogs(string host)
    {
        Configuracao(host)[ChaveEndpointSeq].Should().EndWith(SeqFalso.RotaLogs);
    }

    [Theory]
    [MemberData(nameof(HostsServiceDefaults))]
    public void Configuracao_Deve_ApontarOEndpointTracesDoSeqParaARotaDeTraces(string host)
    {
        Configuracao(host)[ChaveEndpointTracesSeq].Should().EndWith(SeqFalso.RotaTraces);
    }

    [Theory]
    [MemberData(nameof(HostsServiceDefaults))]
    public void Configuracao_Deve_ApontarOEndpointMetricasDoSeqParaARotaDeMetricas(string host)
    {
        Configuracao(host)[ChaveEndpointMetricasSeq].Should().EndWith(SeqFalso.RotaMetricas);
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public void Configuracao_Deve_NaoTerApiKey(string host)
    {
        Configuracao(host)
            .AsEnumerable()
            .Select(item => item.Key)
            .Should().NotContain(chave => ConfigurationPath.GetSectionKey(chave).Equals("apiKey", StringComparison.OrdinalIgnoreCase));
    }

    // O sink do pacote, por nome, mandaria ao Seq sem o piso de nível e com as variáveis OTEL_* do ambiente.
    [Theory]
    [MemberData(nameof(Hosts))]
    public void Configuracao_Deve_TerOSeqOtlpComoUnicoSinkOtlp(string host)
    {
        string?[] sinks = Configuracao(host)
            .AsEnumerable()
            .Where(item => ConfigurationPath.GetSectionKey(item.Key) == "Name")
            .Select(item => item.Value)
            .ToArray();

        sinks.Should().ContainSingle(sink => sink == nameof(SeqOtlpExtensions.SeqOtlp))
            .And.NotContain(["OpenTelemetry", "Seq"]);
    }

    private static IConfiguration Configuracao(string host)
    {
        string pasta = Path.Combine(AppContext.BaseDirectory, "Hosts", host);

        return new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(pasta, "appsettings.json"), optional: false)
            .AddJsonFile(Path.Combine(pasta, "appsettings.Development.json"), optional: false)
            .Build();
    }
}
