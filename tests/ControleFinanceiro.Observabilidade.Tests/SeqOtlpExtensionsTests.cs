using ControleFinanceiro.Tests.Shared;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Parsing;
using System.Diagnostics;

namespace ControleFinanceiro.Observabilidade.Tests;

public sealed class SeqOtlpExtensionsTests : IDisposable
{
    private const string NomeServico = "servico-teste";

    private readonly SeqFalso _seq = new();

    public void Dispose() => _seq.Dispose();

    [Theory, AutoData]
    public async Task SeqOtlp_Quando_EventoComExcecao_Deve_RepassarTemplatePropriedadesNivelTraceEExcecao(string arquivo, string mensagem)
    {
        ActivityTraceId trace = ActivityTraceId.CreateRandom();
        ActivitySpanId span = ActivitySpanId.CreateRandom();
        LogEvent evento = new(
            DateTimeOffset.Now,
            LogEventLevel.Warning,
            new FormatException(mensagem),
            new MessageTemplateParser().Parse("Falha ao ler {Arquivo}"),
            [new LogEventProperty("Arquivo", new ScalarValue(arquivo))],
            trace,
            span);

        await RegistrarAsync(logger => logger.Write(evento));

        _seq.Texto.Should()
            .Contain("Falha ao ler {Arquivo}")
            .And.Contain(arquivo)
            .And.Contain(nameof(LogEventLevel.Warning))
            .And.Contain(typeof(FormatException).FullName)
            .And.Contain(mensagem);
        Corpo().Should().ContainInConsecutiveOrder(Bytes(trace.ToHexString())).And.ContainInConsecutiveOrder(Bytes(span.ToHexString()));
    }

    [Theory, AutoData]
    public async Task SeqOtlp_Quando_NivelPedidoAbaixoInformation_Deve_DescartarDebug(string marcadorDebug)
    {
        await RegistrarAsync(
            logger =>
            {
                logger.Debug("Depuração {Marcador}", marcadorDebug);
                logger.Information("Informação");
            },
            LogEventLevel.Debug);

        _seq.Texto.Should().Contain("Informação").And.NotContain(marcadorDebug);
    }

    [Theory, AutoData]
    public async Task SeqOtlp_Deve_MandarAoEndpointComAChaveEONomeServico(string apiKey)
    {
        await RegistrarAsync(logger => logger.Information("Informação"), apiKey: apiKey);

        RequisicaoSeq requisicao = _seq.Requisicoes.Should().ContainSingle().Subject;
        requisicao.Caminho.Should().Be(SeqFalso.RotaLogs);
        requisicao.ApiKey.Should().Be(apiKey);
        _seq.RecebeuAtributo("service.name", NomeServico).Should().BeTrue();
    }

    // No AppHost, as OTEL_* apontam para o dashboard do Aspire; no cliente MCP, podem apontar para a telemetria dele.
    [Fact]
    public async Task SeqOtlp_Quando_VariaveisOtelNoAmbiente_Deve_IgnorarAsVariaveis()
    {
        using SeqFalso outroDestino = new();
        Dictionary<string, string?> variaveis = new()
        {
            ["OTEL_EXPORTER_OTLP_ENDPOINT"] = outroDestino.Url,
            ["OTEL_RESOURCE_ATTRIBUTES"] = "service.name=outro-servico",
            ["OTEL_SERVICE_NAME"] = "outro-servico",
        };
        Dictionary<string, string?> anteriores = variaveis.Keys.ToDictionary(variavel => variavel, Environment.GetEnvironmentVariable);

        try
        {
            foreach ((string variavel, string? valor) in variaveis)
                Environment.SetEnvironmentVariable(variavel, valor);

            await RegistrarAsync(logger => logger.Information("Informação"));
        }
        finally
        {
            foreach ((string variavel, string? valor) in anteriores)
                Environment.SetEnvironmentVariable(variavel, valor);
        }

        outroDestino.Requisicoes.Should().BeEmpty();
        _seq.RecebeuAtributo("service.name", NomeServico).Should().BeTrue();
        _seq.Texto.Should().NotContain("outro-servico");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task SeqOtlp_Quando_EndpointVazio_Deve_AceitarEventosSemMandarNada(string? endpoint)
    {
        await using (Logger logger = new LoggerConfiguration().WriteTo.SeqOtlp(NomeServico, endpoint).CreateLogger())
            logger.Information("Informação");

        _seq.Requisicoes.Should().BeEmpty();
    }

    private async Task RegistrarAsync(Action<ILogger> registrar, LogEventLevel nivel = SeqOtlpExtensions.NivelMinimo, string? apiKey = null)
    {
        await using Logger logger = new LoggerConfiguration()
            .MinimumLevel.Verbose()
            .WriteTo.SeqOtlp(NomeServico, _seq.UrlLogs, apiKey, nivel)
            .CreateLogger();

        registrar(logger);
    }

    private byte[] Corpo() => _seq.Requisicoes.Single().Corpo;

    private static byte[] Bytes(string hexadecimal) => Convert.FromHexString(hexadecimal);
}
