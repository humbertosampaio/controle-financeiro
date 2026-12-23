extern alias webapi;

using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.AdicionarConta;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using Microsoft.AspNetCore.Mvc.Testing;
using System.Net;

namespace ControleFinanceiro.WebApi.Tests.Infraestrutura;

/// <summary>
/// O log da API no Seq local: uma API em memória à parte, no ambiente <c>Testes</c> e no Postgres do container da suíte,
/// com o endpoint de log apontando para o <see cref="SeqFalso"/>, como no desenvolvimento.
/// </summary>
[Collection(ApiCollection.Nome)]
public sealed class LogSeqTests : IAsyncLifetime
{
    /// <summary>
    /// O endpoint e o nível do sink vão por variável de ambiente, e não pelo <c>UseSetting</c>: o
    /// <see cref="WebApplicationFactory{TEntryPoint}"/> passa à API também as seções acima da chave, com texto vazio, e o
    /// Serilog leria a seção <c>Seq</c> como um sink sem nome.
    /// </summary>
    private const string VariavelEndpointSeq = "Serilog__WriteTo__Seq__Args__endpoint";

    /// <summary>Em <c>Warning</c>, o sink só manda o registro se a API o gravar nesse nível ou acima.</summary>
    private const string VariavelNivelSeq = "Serilog__WriteTo__Seq__Args__restrictedToMinimumLevel";

    /// <summary>O prazo para o lote do sink chegar ao <see cref="SeqFalso"/>.</summary>
    private static readonly TimeSpan _prazoLog = TimeSpan.FromSeconds(10);

    private static readonly TimeSpan _intervaloConferencia = TimeSpan.FromMilliseconds(50);

    private readonly ApiComPostgresFixture _api;
    private readonly SeqFalso _seq = new();
    private WebApplicationFactory<webapi::Program> _factory = null!;
    private HttpClient _client = null!;

    public LogSeqTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public async Task InitializeAsync()
    {
        await _api.ResetarBancoAsync();

        _factory = _api.CriarApi();

        // Só durante a partida, que é quando a API lê a configuração do log: as outras APIs do processo não a veem.
        Environment.SetEnvironmentVariable(VariavelEndpointSeq, _seq.UrlLogs);
        Environment.SetEnvironmentVariable(VariavelNivelSeq, "Warning");
        try
        {
            _client = _factory.CreateClient();
        }
        finally
        {
            Environment.SetEnvironmentVariable(VariavelEndpointSeq, value: null);
            Environment.SetEnvironmentVariable(VariavelNivelSeq, value: null);
        }
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
        _seq.Dispose();
    }

    [Theory, ApiAutoData]
    public async Task Requisicao_Quando_RecusadaPorErro_Deve_MandarWarningComOCodigoEADescricaoAoSeq(
        CadastrarUsuarioRequest cadastro,
        AdicionarContaRequest conta)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.AdicionarContaAsync(idUsuario, conta);

        using HttpResponseMessage resposta = await _client.PostAsJsonAsync(
            new Uri($"/api/usuarios/{idUsuario}/contas", UriKind.Relative),
            conta);

        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await EsperarCodigoAsync("Contas.JaCadastrada");
        _seq.RecebeuAtributo("Codigo", "Contas.JaCadastrada").Should().BeTrue();
        _seq.Texto.Should().Contain("O usuário já tem uma conta");
    }

    /// <summary>
    /// Espera o <paramref name="codigo"/> chegar ao <see cref="SeqFalso"/> ou o prazo acabar: sem lançar, para as
    /// asserções seguintes dizerem o que faltou.
    /// </summary>
    private async Task EsperarCodigoAsync(string codigo)
    {
        using CancellationTokenSource prazo = new(_prazoLog);
        while (!_seq.RecebeuAtributo("Codigo", codigo) && !prazo.IsCancellationRequested)
            await Task.Delay(_intervaloConferencia, CancellationToken.None);
    }
}
