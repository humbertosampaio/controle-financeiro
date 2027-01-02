extern alias webapi;

using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Infrastructure.Pluggy.Options;
using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.Tests.Shared.Api.Importacoes;
using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using ControleFinanceiro.Tests.Shared.Observabilidade;
using ControleFinanceiro.WebApi.Endpoints.Contas.Adicionar;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using System.Net;

namespace ControleFinanceiro.WebApi.Tests.Infraestrutura;

/// <summary>
/// O log da API no Seq local: uma API em memória à parte, no ambiente <c>Testes</c> e no Postgres do container da suíte,
/// com o endpoint de log apontando para o <see cref="SeqFalso"/>, como no desenvolvimento, e com a Pluggy simulada e o
/// relógio da fixture.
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

    public LogSeqTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public async Task InitializeAsync()
    {
        await _api.ResetarBancoAsync();

        _factory = _api
            .CriarApi()
            .WithWebHostBuilder(builder => builder
                .UseSetting($"{PluggyOptions.Secao}:{nameof(PluggyOptions.Url)}", _api.PluggySimulada.Url.ToString())
                .ConfigureTestServices(servicos => servicos.AddTransient<TimeProvider>(_ => _api.Relogio)));

        // Só durante a partida, que é quando a API lê a configuração do log: as outras APIs do processo não a veem.
        Environment.SetEnvironmentVariable(VariavelEndpointSeq, _seq.UrlLogs);
        Environment.SetEnvironmentVariable(VariavelNivelSeq, "Warning");
        try
        {
            _factory.StartServer();
        }
        finally
        {
            Environment.SetEnvironmentVariable(VariavelEndpointSeq, value: null);
            Environment.SetEnvironmentVariable(VariavelNivelSeq, value: null);
        }
    }

    public async Task DisposeAsync()
    {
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

        using HttpResponseMessage resposta = await _factory.CriarCliente(idUsuario).PostAsJsonAsync(
            new Uri("/api/contas", UriKind.Relative),
            conta);

        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await EsperarAsync(() => _seq.RecebeuAtributo("Codigo", "Contas.JaCadastrada"));
        _seq.RecebeuAtributo("Codigo", "Contas.JaCadastrada").Should().BeTrue();
        _seq.Texto.Should().Contain("O usuário já tem uma conta");
    }

    // O valor da fatura vai à resposta da API, e nunca ao log, que sai para arquivo e para o Seq.
    [Theory, ApiAutoData]
    public async Task Sincronizacao_Quando_FaturaNaoSomaOTotalCobrado_Deve_MandarWarningSemValorAoSeq(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        ReaisNaoNegativo valorFaltante,
        Guid idCartaoPluggy)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResponderApenasCartaoAsync(idCartaoPluggy, fatura.Banco, fatura.CompletaComTotal(fatura.TotalLancamentos + valorFaltante));

        using HttpResponseMessage resposta = await _factory.CriarCliente(idUsuario).PostAsJsonAsync(
            new Uri("/api/sincronizacoes", UriKind.Relative),
            new { });

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        await EsperarAsync(() => _seq.Texto.Contains("não fecha com o total", StringComparison.Ordinal));
        _seq.Texto.Should().Contain("não fecha com o total cobrado pelo banco: os lançamentos gravados somam menos que ele.");
        _seq.Texto.Should().NotContain("R$ ");
    }

    /// <summary>
    /// Espera o <see cref="SeqFalso"/> receber o que a <paramref name="condicao"/> procura ou o prazo acabar: sem lançar,
    /// para as asserções seguintes dizerem o que faltou.
    /// </summary>
    private static async Task EsperarAsync(Func<bool> condicao)
    {
        using CancellationTokenSource prazo = new(_prazoLog);
        while (!condicao() && !prazo.IsCancellationRequested)
            await Task.Delay(_intervaloConferencia, CancellationToken.None);
    }
}
