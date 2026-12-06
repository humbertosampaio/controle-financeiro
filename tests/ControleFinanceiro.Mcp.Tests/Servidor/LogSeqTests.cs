using CliWrap.Buffered;
using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Mcp.Tests.Infraestrutura;
using ControleFinanceiro.Tests.Shared;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using System.Diagnostics;

namespace ControleFinanceiro.Mcp.Tests.Servidor;

[Collection(ServidorMcpCollection.Nome)]
public sealed class LogSeqTests : IDisposable
{
    /// <summary>Uma porta em que nada escuta: a conexão é recusada na hora.</summary>
    private const string EndpointForaDoAr = "http://127.0.0.1:1/ingest/otlp/v1/logs";

    /// <summary>Folgado: a partida e o encerramento levam poucos segundos, e o limite só pega uma espera pelo Seq.</summary>
    private static readonly TimeSpan _tempoMaximoComSeqForaDoAr = TimeSpan.FromSeconds(30);

    private readonly ServidorMcpFixture _fixture;
    private readonly SeqFalso _seq = new();

    public LogSeqTests(ServidorMcpFixture fixture)
    {
        _fixture = fixture;
    }

    public void Dispose() => _seq.Dispose();

    [Fact]
    public async Task Executar_Quando_SeqForaDoAr_Deve_EncerrarComoSemSeqEGravarOArquivo()
    {
        string caminhoLog = ServidorMcpFixture.NovoCaminhoLog();
        Stopwatch cronometro = Stopwatch.StartNew();

        BufferedCommandResult execucao = await ServidorMcpFixture.ExecutarSemClienteMcpAsync(
            _fixture.ConexaoDoContainer,
            caminhoLog,
            endpointSeq: EndpointForaDoAr);

        cronometro.Elapsed.Should().BeLessThan(_tempoMaximoComSeqForaDoAr);
        execucao.ExitCode.Should().Be(0);
        execucao.StandardOutput.Should().BeEmpty();
        LerLog(Path.GetDirectoryName(caminhoLog)!).Should().Contain("Application started");
    }

    [Fact]
    public async Task ChamarFerramenta_Quando_LancaExcecao_Deve_MandarAExcecaoAoSeqComONomeServicoEOIdProcesso()
    {
        string caminhoLog = ServidorMcpFixture.NovoCaminhoLog();

        // Descartar o cliente fecha o stdin, e o servidor esvazia o log ao sair.
        await using (McpClient clienteMcp = await ServidorMcpFixture.IniciarClienteMcpAsync(
            _fixture.ConexaoDoContainer,
            idUsuario: null,
            caminhoLog,
            _seq.UrlLogs))
        {
            CallToolResult resultado = await clienteMcp.CallToolAsync(Tools.ListarTransacoes, new Dictionary<string, object?> { ["ano"] = 2026, ["mes"] = 3 });
            resultado.IsError.Should().BeTrue();
        }

        _seq.Requisicoes.Should().OnlyContain(requisicao => requisicao.Caminho == SeqFalso.RotaLogs);
        _seq.RecebeuAtributo("service.name", "mcp").Should().BeTrue();
        _seq.Texto.Should()
            .Contain("IdProcesso")
            .And.Contain($"\"{Tools.ListarTransacoes}\" threw an unhandled exception")
            .And.Contain("System.InvalidOperationException")
            .And.Contain("UsuarioAtualConfigurado");
    }

    /// <summary>O texto de todos os arquivos da pasta, que o sink pode dividir por dia ou por tamanho.</summary>
    private static string LerLog(string pasta) =>
        string.Concat(Directory.EnumerateFiles(pasta).Order().Select(File.ReadAllText));
}
