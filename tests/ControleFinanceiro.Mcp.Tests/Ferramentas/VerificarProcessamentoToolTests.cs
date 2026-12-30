using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Domain.Importacoes.Eventos;
using ControleFinanceiro.Infrastructure.Persistence;
using ControleFinanceiro.Infrastructure.Persistence.Outbox;
using ControleFinanceiro.Mcp.Tests.Infraestrutura;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using ModelContextProtocol.Client;

namespace ControleFinanceiro.Mcp.Tests.Ferramentas;

/// <summary>
/// As contagens pelo processo real, sobre mensagens gravadas fora dele. O texto inteiro da resposta é comparado, para nada
/// da mensagem sair além das contagens.
/// </summary>
[Collection(ServidorMcpCollection.Nome)]
public sealed class VerificarProcessamentoToolTests : IAsyncLifetime
{
    /// <summary>As falhas depois das quais o worker desiste da mensagem, como no padrão dele.</summary>
    private const int FalhasMaximas = 10;

    private readonly TimeProvider _relogio = new FakeTimeProvider();
    private readonly ServidorMcpFixture _servidor;

    public VerificarProcessamentoToolTests(ServidorMcpFixture servidor)
    {
        _servidor = servidor;
    }

    public Task InitializeAsync() => _servidor.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Esquema_Deve_NaoTerParametros()
    {
        McpClientTool ferramenta = await _servidor.ClienteMcp.ObterFerramentaAsync(Tools.VerificarProcessamento);

        ferramenta.ProtocolTool.InputSchema.GetProperty("properties").EnumerateObject().Should().BeEmpty();
    }

    [Fact]
    public async Task Verificar_Quando_FilaVazia_Deve_DevolverOsDoisZeros()
    {
        string resposta = await VerificarAsync();

        resposta.Should().Be("""{"pendentesSemFalha":0,"pendentesComFalha":0}""");
    }

    // O usuário só é lido quando uma consulta chega ao filtro: a contagem não depende dele.
    [Theory, DomainAutoData]
    public async Task Verificar_Quando_SemUsuarioConfigurado_Deve_ContarAsMensagens(FaturaCartaoImportadaEvent evento)
    {
        await GravarMensagemAsync(evento);
        await using McpClient clienteMcp = await ServidorMcpFixture.IniciarClienteMcpAsync(_servidor.ConexaoDoContainer, idUsuario: null);

        string resposta = await VerificarAsync(clienteMcp);

        resposta.Should().Be("""{"pendentesSemFalha":1,"pendentesComFalha":0}""");
    }

    [Theory, DomainAutoData]
    public async Task Verificar_Quando_MensagemNova_Deve_ContarEmPendentesSemFalha(FaturaCartaoImportadaEvent evento)
    {
        await GravarMensagemAsync(evento);

        string resposta = await VerificarAsync();

        resposta.Should().Be("""{"pendentesSemFalha":1,"pendentesComFalha":0}""");
    }

    [Theory, DomainAutoData]
    public async Task Verificar_Quando_MensagensFalharam_Deve_ContarApenasElasEmPendentesComFalha(
        FaturaCartaoImportadaEvent[] eventosNovos,
        FaturaCartaoImportadaEvent eventoComFalha,
        FaturaCartaoImportadaEvent eventoAbandonado,
        string erro)
    {
        foreach (FaturaCartaoImportadaEvent evento in eventosNovos)
            await GravarMensagemAsync(evento);
        Guid idMensagemComFalha = await GravarMensagemAsync(eventoComFalha);
        await RegistrarFalhaAsync(idMensagemComFalha, erro);
        Guid idMensagemAbandonada = await GravarMensagemAsync(eventoAbandonado);
        for (int falha = 0; falha < FalhasMaximas; falha++)
            await RegistrarFalhaAsync(idMensagemAbandonada, erro);

        string resposta = await VerificarAsync();

        resposta.Should().Be($$"""{"pendentesSemFalha":{{eventosNovos.Length}},"pendentesComFalha":2}""");
    }

    [Theory, DomainAutoData]
    public async Task Verificar_Quando_MensagensProcessadas_Deve_NaoContarNenhuma(
        FaturaCartaoImportadaEvent eventoSemFalha,
        FaturaCartaoImportadaEvent eventoComFalha,
        string erro)
    {
        await GravarMensagemAsync(eventoSemFalha);
        Guid idMensagemComFalha = await GravarMensagemAsync(eventoComFalha);
        await RegistrarFalhaAsync(idMensagemComFalha, erro);
        await MarcarTodasProcessadasAsync();

        string resposta = await VerificarAsync();

        resposta.Should().Be("""{"pendentesSemFalha":0,"pendentesComFalha":0}""");
    }

    private Task<string> VerificarAsync() => VerificarAsync(_servidor.ClienteMcp);

    private static async Task<string> VerificarAsync(McpClient clienteMcp) =>
        (await clienteMcp.CallToolAsync(Tools.VerificarProcessamento, new Dictionary<string, object?>())).Texto;

    private async Task<Guid> GravarMensagemAsync(FaturaCartaoImportadaEvent evento)
    {
        await using ControleFinanceiroDbContext dbContext = _servidor.CriarDbContext(_servidor.Usuario.Id);
        new MensagemOutboxRepository(dbContext, _relogio).Adicionar([evento]);
        MensagemOutbox mensagem = dbContext.MensagensOutbox.Local.Single();
        await dbContext.SaveChangesAsync();

        return mensagem.Id;
    }

    private async Task RegistrarFalhaAsync(Guid idMensagem, string erro)
    {
        await using ControleFinanceiroDbContext dbContext = _servidor.CriarDbContext(_servidor.Usuario.Id);
        await new MensagemOutboxRepository(dbContext, _relogio).RegistrarFalhaAsync(idMensagem, erro, CancellationToken.None);
    }

    // A marca de processada é interna da Persistence, e só o ProcessadorOutbox a chama.
    private async Task MarcarTodasProcessadasAsync()
    {
        DateTimeOffset processadaEm = _relogio.GetUtcNow();

        await using ControleFinanceiroDbContext dbContext = _servidor.CriarDbContext(_servidor.Usuario.Id);
        await dbContext.MensagensOutbox.ExecuteUpdateAsync(propriedades => propriedades
            .SetProperty(mensagem => mensagem.ProcessadaEm, processadaEm));
    }
}
