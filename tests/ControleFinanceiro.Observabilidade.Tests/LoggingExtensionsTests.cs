using ControleFinanceiro.Tests.Shared.Observabilidade;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ControleFinanceiro.Observabilidade.Tests;

/// <summary>
/// O que o <c>AddLogging</c> manda ao Seq: a chave de ingestão, lida de <c>Seq:ApiKey</c> e entregue ao sink do Serilog, e o
/// <c>IdProcesso</c> em cada evento; e o log de cada host separado do de outro no mesmo processo.
/// </summary>
public sealed class LoggingExtensionsTests : IDisposable
{
    private readonly SeqFalso _seq = new();

    public void Dispose() => _seq.Dispose();

    [Theory, AutoData]
    public async Task AddLogging_Quando_ApiKeySeq_Deve_MandarAoSeqComAChave(string apiKey)
    {
        await RegistrarAsync(new Dictionary<string, string?> { ["Seq:ApiKey"] = apiKey });

        _seq.Requisicoes.Should().NotBeEmpty().And.OnlyContain(requisicao => requisicao.ApiKey == apiKey);
    }

    [Theory, AutoData]
    public async Task AddLogging_Quando_ApenasApiKeyNoSink_Deve_MandarAoSeqSemChave(string apiKey)
    {
        await RegistrarAsync(new Dictionary<string, string?> { ["Serilog:WriteTo:Seq:Args:apiKey"] = apiKey });

        _seq.Requisicoes.Should().NotBeEmpty().And.OnlyContain(requisicao => requisicao.ApiKey == null);
    }

    /// <summary>Vários processos do servidor MCP podem mandar ao mesmo Seq: o <c>IdProcesso</c> os separa.</summary>
    [Fact]
    public async Task AddLogging_Deve_MandarAoSeqOIdProcesso()
    {
        await RegistrarAsync([]);

        _seq.Texto.Should().Contain("IdProcesso");
    }

    [Theory, AutoData]
    public async Task AddLogging_Quando_SemSinkSeq_Deve_NaoCriarAChaveNoSink(string apiKey)
    {
        HostApplicationBuilder builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = Environments.Production,
        });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Seq:ApiKey"] = apiKey });

        builder.AddLogging();
        await builder.FecharLogAsync();

        builder.Configuration.GetSection("Serilog:WriteTo:Seq").Exists().Should().BeFalse();
    }

    /// <summary>A API em memória de um teste pode encerrar depois de a do teste seguinte ter subido.</summary>
    [Theory, AutoData]
    public async Task FecharLogAsync_Quando_OutroHostSubiuDepois_Deve_ManterOLogDoOutro(string marcador)
    {
        using SeqFalso seqHostAnterior = new();
        HostApplicationBuilder builderAnterior = CriarBuilder(seqHostAnterior);
        HostApplicationBuilder builderSeguinte = CriarBuilder(_seq);
        builderAnterior.AddLogging();
        builderSeguinte.AddLogging();

        await builderAnterior.FecharLogAsync();
        await LogarEFecharAsync(builderSeguinte, marcador);

        _seq.Texto.Should().Contain(marcador);
    }

    [Theory, AutoData]
    public async Task AddLogging_Quando_OutroHostSubiuDepois_Deve_MandarAoProprioSeq(string marcador)
    {
        using SeqFalso seqHostSeguinte = new();
        HostApplicationBuilder builderAnterior = CriarBuilder(_seq);
        HostApplicationBuilder builderSeguinte = CriarBuilder(seqHostSeguinte);
        builderAnterior.AddLogging();
        builderSeguinte.AddLogging();

        await LogarEFecharAsync(builderAnterior, marcador);
        await builderSeguinte.FecharLogAsync();

        _seq.Texto.Should().Contain(marcador);
        seqHostSeguinte.Texto.Should().NotContain(marcador);
    }

    /// <summary>O <c>RunAsync</c> descarta o host antes de a exceção chegar a quem a registra.</summary>
    [Theory, AutoData]
    public async Task RegistrarFalhaFatal_Quando_HostDescartado_Deve_MandarAoSeq(Exception excecao, string mensagem)
    {
        HostApplicationBuilder builder = CriarBuilder(_seq);
        builder.AddLogging();
        using (IHost host = builder.Build())
            host.Services.GetRequiredService<ILogger<LoggingExtensionsTests>>();

        builder.RegistrarFalhaFatal(excecao, mensagem);
        await builder.FecharLogAsync();

        _seq.Texto.Should().Contain(mensagem).And.Contain(excecao.Message);
    }

    [Theory, AutoData]
    public async Task RegistrarFalhaFatal_Quando_OutroHostSubiuDepois_Deve_MandarAoProprioSeq(Exception excecao, string mensagem)
    {
        using SeqFalso seqHostSeguinte = new();
        HostApplicationBuilder builderAnterior = CriarBuilder(_seq);
        HostApplicationBuilder builderSeguinte = CriarBuilder(seqHostSeguinte);
        builderAnterior.AddLogging();
        builderSeguinte.AddLogging();

        builderAnterior.RegistrarFalhaFatal(excecao, mensagem);
        await builderAnterior.FecharLogAsync();
        await builderSeguinte.FecharLogAsync();

        _seq.Texto.Should().Contain(mensagem);
        seqHostSeguinte.Texto.Should().NotContain(mensagem);
    }

    /// <summary>Loga pelo <see cref="ILogger{TCategoryName}"/> do host, como a aplicação, e fecha o log para o lote sair.</summary>
    private static async Task LogarEFecharAsync(HostApplicationBuilder builder, string marcador)
    {
        using IHost host = builder.Build();
        host.Services
            .GetRequiredService<ILogger<LoggingExtensionsTests>>()
            .LogInformation("Evento {Marcador}", marcador);
        await builder.FecharLogAsync();
    }

    /// <summary>Sobe o log com o sink <c>SeqOtlp</c> apontando para o Seq falso e a <paramref name="configuracao"/> do caso.</summary>
    private async Task RegistrarAsync(Dictionary<string, string?> configuracao)
    {
        HostApplicationBuilder builder = CriarBuilder(_seq);
        builder.Configuration.AddInMemoryCollection(configuracao);

        builder.AddLogging();
        await LogarEFecharAsync(builder, "Evento");
    }

    private static HostApplicationBuilder CriarBuilder(SeqFalso seq)
    {
        HostApplicationBuilder builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = Environments.Production,
        });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Serilog:Using:0"] = "ControleFinanceiro.Observabilidade",
            ["Serilog:WriteTo:Seq:Name"] = "SeqOtlp",
            ["Serilog:WriteTo:Seq:Args:serviceName"] = "servico-teste",
            ["Serilog:WriteTo:Seq:Args:endpoint"] = seq.UrlLogs,
        });

        return builder;
    }
}
