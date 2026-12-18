using CliWrap.Buffered;
using ControleFinanceiro.Mcp.Tests.Infraestrutura;
using System.Diagnostics;

namespace ControleFinanceiro.Mcp.Tests.Servidor;

[Collection(ServidorMcpCollection.Nome)]
public sealed class LogSeqTests
{
    /// <summary>Uma porta em que nada escuta: a conexão é recusada na hora.</summary>
    private const string EndpointForaDoAr = "http://127.0.0.1:1/ingest/otlp/v1/logs";

    /// <summary>Folgado: a partida e o encerramento levam poucos segundos, e o limite só pega uma espera pelo Seq.</summary>
    private static readonly TimeSpan _tempoMaximoComSeqForaDoAr = TimeSpan.FromSeconds(30);

    private readonly ServidorMcpFixture _fixture;

    public LogSeqTests(ServidorMcpFixture fixture)
    {
        _fixture = fixture;
    }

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

    /// <summary>O texto de todos os arquivos da pasta, que o sink pode dividir por dia ou por tamanho.</summary>
    private static string LerLog(string pasta) =>
        string.Concat(Directory.EnumerateFiles(pasta).Order().Select(File.ReadAllText));
}
