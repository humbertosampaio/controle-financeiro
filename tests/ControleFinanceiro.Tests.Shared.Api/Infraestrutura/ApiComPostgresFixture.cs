extern alias webapi;
extern alias worker;

using ControleFinanceiro.AppHost.Resources;
using ControleFinanceiro.Application;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Infrastructure.Persistence;
using ControleFinanceiro.Infrastructure.Pluggy;
using ControleFinanceiro.Infrastructure.Pluggy.Options;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Cartoes.Adicionar;
using ControleFinanceiro.WebApi.Endpoints.Categorias.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Contas.Adicionar;
using ControleFinanceiro.WebApi.Endpoints.Despesas;
using ControleFinanceiro.WebApi.Endpoints.Despesas.CadastrarRecorrente;
using ControleFinanceiro.WebApi.Endpoints.Empresas.Cadastrar;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using Respawn;
using System.Globalization;
using System.Net;
using Testcontainers.PostgreSql;
using worker::ControleFinanceiro.Worker;
using worker::ControleFinanceiro.Worker.OpenFinance;

namespace ControleFinanceiro.Tests.Shared.Api.Infraestrutura;

/// <summary>
/// Sobe um Postgres descartável e a API em memória apontando para ele, uma vez para a suíte inteira.
/// A API roda no ambiente <see cref="AmbienteTestes"/>, que não carrega os User Secrets nem o
/// <c>appsettings.Development.json</c>, e o schema vem das migrations reais, aplicadas pela fixture.
/// Sem Docker, a fixture falha e os testes falham junto: não são pulados.
/// </summary>
public sealed class ApiComPostgresFixture : IAsyncLifetime
{
    private static readonly Uri _rotaCadastro = new("/api/usuarios", UriKind.Relative);

    /// <summary>
    /// O ambiente da API dos testes. Fora de Development, ela não lê os User Secrets, onde está a conexão do banco local
    /// com dados reais, nem os endpoints do Seq local do <c>appsettings.Development.json</c>.
    /// </summary>
    private const string AmbienteTestes = "Testes";

    /// <summary>O intervalo do laço do worker, curto para o teste que o sobe não esperar.</summary>
    private const string IntervaloWorkerCurto = "00:00:00.100";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder(PostgresImagem.Completa).Build();

    /// <summary>O itemId da primeira conexão da seção <c>Pluggy</c> da API dos testes.</summary>
    public const string ItemPrimeiraConexao = "0f6b3c1e-8d2a-4f5b-9c7e-1a2b3c4d5e6f";

    /// <summary>O itemId da segunda conexão da seção <c>Pluggy</c> da API dos testes.</summary>
    public const string ItemSegundaConexao = "7d4e2a9b-3c1f-4e8d-a6b5-9f8e7d6c5b4a";

    /// <summary>A chave da configuração com a margem padrão das recorrentes.</summary>
    public const string ChaveMargemValorPadrao =
        $"{DespesasRecorrentesOptions.Secao}:{nameof(DespesasRecorrentesOptions.MargemValorPadrao)}";

    /// <summary>
    /// A margem padrão das recorrentes na API dos testes, diferente da do <c>appsettings.json</c>, para o teste provar que ela
    /// vem da configuração.
    /// </summary>
    public const decimal MargemValorPadrao = 12.5m;

    /// <summary>A Pluggy que a API dos testes chama, num container do WireMock.</summary>
    public PluggySimulada PluggySimulada { get; } = new();

    /// <summary>
    /// O relógio da API, no mesmo instante do <see cref="TimeProvider"/> do AutoFixture, para a janela da sincronização
    /// cobrir as datas dos lançamentos de teste. Recriado a cada teste, pelo <see cref="ResetarBancoAsync"/>.
    /// </summary>
    public FakeTimeProvider Relogio { get; private set; } = CriarRelogio();

    private WebApplicationFactory<webapi::Program>? _factory;
    private Respawner? _respawner;
    private ServiceProvider? _servicosWorker;

    /// <summary>O cliente sem usuário, para o cadastro dele, que não exige autenticação, e para os testes do 401.</summary>
    public HttpClient Client { get; private set; } = null!;

    public string ConexaoDoContainer => _postgres.GetConnectionString();

    /// <summary>O container raiz da API, fora de qualquer escopo.</summary>
    public IServiceProvider ServiceProvider => Factory.Services;

    private WebApplicationFactory<webapi::Program> Factory =>
        _factory ?? throw new InvalidOperationException("A API ainda não subiu.");

    /// <summary>
    /// O container do worker, montado como o <c>Program.cs</c> dele, apontando para o Postgres do container e com o
    /// intervalo do laço curto. Montado uma vez: um provedor por teste dispara o aviso de muitos provedores do EF.
    /// </summary>
    public IServiceProvider ServicosWorker =>
        _servicosWorker ?? throw new InvalidOperationException("O worker ainda não foi montado.");

    /// <summary>
    /// A seção da Pluggy fictícia, que passa na conferência da partida, com as duas conexões
    /// <see cref="ItemPrimeiraConexao"/> e <see cref="ItemSegundaConexao"/>; sem o <see cref="PluggyOptions.Url"/>.
    /// </summary>
    private static readonly Dictionary<string, string?> _secaoPluggyFicticia = new()
    {
        [$"{PluggyOptions.Secao}:{nameof(PluggyOptions.ClientId)}"] = "client-id-testes",
        [$"{PluggyOptions.Secao}:{nameof(PluggyOptions.ClientSecret)}"] = "client-secret-testes",
        [$"{PluggyOptions.Secao}:{nameof(PluggyOptions.Itens)}:0"] = ItemPrimeiraConexao,
        [$"{PluggyOptions.Secao}:{nameof(PluggyOptions.Itens)}:1"] = ItemSegundaConexao,
    };

    /// <summary>
    /// Uma API em memória no ambiente <see cref="AmbienteTestes"/>, no Postgres do container e com a seção da Pluggy
    /// fictícia; sem o <see cref="PluggyOptions.Url"/>, que quem chama a Pluggy aponta para a <see cref="PluggySimulada"/>.
    /// O teste que precisa de uma API à parte acrescenta o que é dele pelo <c>WithWebHostBuilder</c> e a descarta.
    /// </summary>
    public WebApplicationFactory<webapi::Program> CriarApi()
    {
        return new WebApplicationFactory<webapi::Program>()
            .WithWebHostBuilder(builder => _secaoPluggyFicticia
                .Aggregate(builder, (montagem, chave) => montagem.UseSetting(chave.Key, chave.Value))
                .UseEnvironment(AmbienteTestes)
                .UseSetting(ChaveMargemValorPadrao, MargemValorPadrao.ToString(CultureInfo.InvariantCulture))
                .UseSetting("ConnectionStrings:controlefinanceiro", ConexaoDoContainer));
    }

    /// <summary>
    /// Põe na configuração de um worker dos testes a seção da Pluggy fictícia, apontada para a <paramref name="url"/> da
    /// <see cref="PluggySimulada"/>.
    /// </summary>
    public static IConfigurationBuilder UsarPluggyFicticia(IConfigurationBuilder builder, Uri url)
    {
        return builder
            .AddInMemoryCollection(_secaoPluggyFicticia)
            .AddInMemoryCollection([new($"{PluggyOptions.Secao}:{nameof(PluggyOptions.Url)}", url.ToString())]);
    }

    public async Task InitializeAsync()
    {
        // Em paralelo, para a partida da Pluggy simulada não somar ao tempo da do Postgres.
        await Task.WhenAll(_postgres.StartAsync(), PluggySimulada.IniciarAsync());

        _factory = CriarApi()
            .WithWebHostBuilder(builder => builder
                .UseSetting($"{PluggyOptions.Secao}:{nameof(PluggyOptions.Url)}", PluggySimulada.Url.ToString())
                // As repetições dos 5xx continuam; só a espera entre elas some, para o teste não esperar por elas.
                .ConfigureTestServices(servicos => servicos.ConfigureAll<HttpStandardResilienceOptions>(
                    opcoes => opcoes.Retry.Delay = TimeSpan.Zero))
                // Transiente com fábrica: cada requisição pega o relógio do teste em andamento.
                .ConfigureTestServices(servicos => servicos.AddTransient<TimeProvider>(_ => Relogio))
                .ConfigureTestServices(servicos => servicos.AddTransient<IStartupFilter, StatusDeclaradoStartupFilter>())
                // O host só valida o container sozinho em Development.
                .UseDefaultServiceProvider(opcoes =>
                {
                    opcoes.ValidateScopes = true;
                    opcoes.ValidateOnBuild = true;
                }));

        Client = _factory.CreateClient();

        // Uma variável de ambiente com a conexão ainda venceria o UseSetting acima: as migrations e os testes só rodam
        // se a API estiver no Postgres do container.
        string? conexaoDaApi = await ConsultarAsync(db => Task.FromResult(db.Database.GetConnectionString()));
        if (!MesmoBanco(conexaoDaApi, ConexaoDoContainer))
            throw new InvalidOperationException("A API dos testes não está usando o Postgres do container.");

        // Pela mesma razão: com outra Url, a API dos testes chamaria a Pluggy real.
        Uri urlPluggyApi = Factory.Services.GetRequiredService<IOptions<PluggyOptions>>().Value.Url;
        if (urlPluggyApi != PluggySimulada.Url)
            throw new InvalidOperationException("A API dos testes não está usando a Pluggy simulada.");

        await using (AsyncServiceScope escopo = Factory.Services.CreateAsyncScope())
            await escopo.ServiceProvider.GetRequiredService<ControleFinanceiroDbContext>().Database.MigrateAsync();

        _servicosWorker = MontarServicosWorker();
        // Como na partida do worker: as opções ligadas à configuração e os validadores achados pela varredura.
        await _servicosWorker.GetRequiredService<IAsyncStartupValidator>().ValidateAsync(CancellationToken.None);

        await using NpgsqlConnection conexao = await AbrirConexaoAsync();
        _respawner = await Respawner.CreateAsync(conexao, new RespawnerOptions
        {
            DbAdapter = DbAdapter.Postgres,
            SchemasToInclude = ["public"],
            TablesToIgnore = ["__EFMigrationsHistory"],
        });
    }

    /// <summary>
    /// Apaga os dados de todas as tabelas, volta a <see cref="PluggySimulada"/> a responder só a autenticação e recria o
    /// <see cref="Relogio"/>. Roda antes de cada teste, não depois: o que um teste que falhou gravou fica no banco para
    /// depuração.
    /// </summary>
    public async Task ResetarBancoAsync()
    {
        if (_respawner is null)
            throw new InvalidOperationException("A API ainda não subiu.");

        await using NpgsqlConnection conexao = await AbrirConexaoAsync();
        await _respawner.ResetAsync(conexao);
        await PluggySimulada.ResetarAsync();
        Relogio = CriarRelogio();
    }

    /// <summary>Um cliente novo que se autentica como o usuário, na API da fixture.</summary>
    public HttpClient CriarCliente(Guid idUsuario) => Factory.CriarCliente(idUsuario);

    /// <summary>Cadastra um usuário pela API, conferindo o 201, e devolve o id dele.</summary>
    public async Task<Guid> CadastrarUsuarioAsync(CadastrarUsuarioRequest cadastro)
    {
        using HttpResponseMessage resposta = await Client.PostAsJsonAsync(_rotaCadastro, cadastro);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created);
        CadastrarUsuarioResponse? corpo = await resposta.Content.ReadFromJsonAsync<CadastrarUsuarioResponse>();
        return corpo!.Id;
    }

    /// <summary>Adiciona um cartão ao usuário pela API, conferindo o 201, e devolve o id dele.</summary>
    public async Task<Guid> AdicionarCartaoAsync(Guid idUsuario, AdicionarCartaoRequest cartao)
    {
        using HttpResponseMessage resposta = await CriarCliente(idUsuario).PostAsJsonAsync(
            new Uri("/api/cartoes", UriKind.Relative),
            cartao);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created);
        AdicionarCartaoResponse? corpo = await resposta.Content.ReadFromJsonAsync<AdicionarCartaoResponse>();
        return corpo!.Id;
    }

    /// <summary>Cadastra uma conta do usuário pela API, conferindo o 201, e devolve o id dela.</summary>
    public async Task<Guid> AdicionarContaAsync(Guid idUsuario, AdicionarContaRequest conta)
    {
        using HttpResponseMessage resposta = await CriarCliente(idUsuario).PostAsJsonAsync(
            new Uri("/api/contas", UriKind.Relative),
            conta);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created);
        AdicionarContaResponse? corpo = await resposta.Content.ReadFromJsonAsync<AdicionarContaResponse>();
        return corpo!.Id;
    }

    /// <summary>
    /// Cadastra categorias do usuário pela API, conferindo o 200, e devolve a categoria de cada item, na ordem dos itens.
    /// </summary>
    public async Task<IReadOnlyList<Guid>> CadastrarCategoriasAsync(Guid idUsuario, CadastrarLoteCategoriasRequest categorias)
    {
        using HttpResponseMessage resposta = await CriarCliente(idUsuario).PostAsJsonAsync(
            new Uri("/api/categorias/lote", UriKind.Relative),
            categorias);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        CadastrarLoteCategoriasResponse? corpo = await resposta.Content.ReadFromJsonAsync<CadastrarLoteCategoriasResponse>();
        return corpo!.IdsCategorias;
    }

    /// <summary>
    /// Cadastra beneficiários do usuário pela API, conferindo o 200, e devolve o beneficiário de cada item, na ordem dos
    /// itens.
    /// </summary>
    public async Task<IReadOnlyList<Guid>> CadastrarBeneficiariosAsync(Guid idUsuario, CadastrarLoteBeneficiariosRequest beneficiarios)
    {
        using HttpResponseMessage resposta = await CriarCliente(idUsuario).PostAsJsonAsync(
            new Uri("/api/beneficiarios/lote", UriKind.Relative),
            beneficiarios);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        CadastrarLoteBeneficiariosResponse? corpo = await resposta.Content.ReadFromJsonAsync<CadastrarLoteBeneficiariosResponse>();
        return corpo!.IdsBeneficiarios;
    }

    /// <summary>Cadastra uma despesa recorrente do usuário pela API, conferindo o 201, e devolve o id dela.</summary>
    public async Task<Guid> CadastrarDespesaRecorrenteAsync(Guid idUsuario, CadastrarDespesaRecorrenteRequest despesaRecorrente)
    {
        using HttpResponseMessage resposta = await CriarCliente(idUsuario).PostAsJsonAsync(
            new Uri("/api/despesas-recorrentes", UriKind.Relative),
            despesaRecorrente);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created);
        CadastrarDespesaRecorrenteResponse? corpo = await resposta.Content.ReadFromJsonAsync<CadastrarDespesaRecorrenteResponse>();
        return corpo!.Id;
    }

    /// <summary>Cadastra uma empresa do usuário pela API, conferindo o 201, e devolve o id dela.</summary>
    public async Task<Guid> CadastrarEmpresaAsync(Guid idUsuario, CadastrarEmpresaRequest empresa)
    {
        using HttpResponseMessage resposta = await CriarCliente(idUsuario).PostAsJsonAsync(
            new Uri("/api/empresas", UriKind.Relative),
            empresa);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created);
        CadastrarEmpresaResponse? corpo = await resposta.Content.ReadFromJsonAsync<CadastrarEmpresaResponse>();
        return corpo!.Id;
    }

    /// <summary>
    /// Executa <paramref name="consulta"/> num escopo novo, com um DbContext sem nada rastreado:
    /// o que ele lê veio do banco, não da memória da requisição.
    /// </summary>
    public async Task<T> ConsultarAsync<T>(Func<ControleFinanceiroDbContext, Task<T>> consulta)
    {
        await using AsyncServiceScope escopo = Factory.Services.CreateAsyncScope();
        ControleFinanceiroDbContext dbContext = escopo.ServiceProvider.GetRequiredService<ControleFinanceiroDbContext>();
        return await consulta(dbContext);
    }

    /// <summary>
    /// Todas as linhas de uma <paramref name="tabela"/>, lidas sem rastreio num escopo novo. Ignora o filtro do
    /// usuário atual: a leitura roda fora de requisição, sem usuário, e o teste confere a tabela inteira.
    /// </summary>
    public Task<List<T>> ObterTodosAsync<T>(Func<ControleFinanceiroDbContext, IQueryable<T>> tabela)
        where T : class
    {
        return ConsultarAsync(db => tabela(db)
            .IgnoreQueryFilters([ControleFinanceiroDbContext.FiltroUsuario])
            .AsNoTracking()
            .ToListAsync());
    }

    public Task<List<DespesaParcelada>> ObterParceladasAsync() => ObterTodosAsync(db => db.Despesas.OfType<DespesaParcelada>());

    /// <summary>
    /// Todos os serviços do tipo <typeparamref name="T"/> registrados no container da API, resolvidos num escopo
    /// novo: confere a composição do <c>Program.cs</c>, e não a de um método de registro isolado.
    /// </summary>
    public IReadOnlyList<T> ObterServicos<T>()
    {
        using IServiceScope escopo = Factory.Services.CreateScope();
        return escopo.ServiceProvider.GetServices<T>().ToList();
    }

    public async Task DisposeAsync()
    {
        if (_servicosWorker is not null)
            await _servicosWorker.DisposeAsync();
        Client?.Dispose();
        if (_factory is not null)
            await _factory.DisposeAsync();
        await _postgres.DisposeAsync();
        await PluggySimulada.DisposeAsync();
    }

    public static bool MesmoBanco(string? conexao, string outra)
    {
        if (string.IsNullOrWhiteSpace(conexao))
            return false;

        NpgsqlConnectionStringBuilder a = new(conexao);
        NpgsqlConnectionStringBuilder b = new(outra);
        return a.Host == b.Host && a.Port == b.Port && a.Database == b.Database;
    }

    /// <summary>Como o <c>TimeProviderCustomization</c> do AutoFixture: o instante inicial dele, no fuso local.</summary>
    private static FakeTimeProvider CriarRelogio()
    {
        FakeTimeProvider relogio = new();
        relogio.SetLocalTimeZone(TimeZoneInfo.Local);
        return relogio;
    }

    private ServiceProvider MontarServicosWorker()
    {
        IConfiguration configuracao = UsarPluggyFicticia(new ConfigurationBuilder(), PluggySimulada.Url)
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:controlefinanceiro"] = ConexaoDoContainer,
                [$"{ProcessamentoOutboxOptions.Secao}:{nameof(ProcessamentoOutboxOptions.Intervalo)}"] = IntervaloWorkerCurto,
                // O laço da sincronização não roda aqui, mas as opções dele são conferidas na partida.
                [$"{SincronizacaoDiariaOptions.Secao}:{nameof(SincronizacaoDiariaOptions.IdUsuario)}"] = Guid.NewGuid().ToString(),
            })
            .Build();

        ServiceCollection servicos = new();
        servicos
            .AddSingleton(configuracao)
            .AddLogging()
            .AddApplication()
            .AddInfrastructurePersistence(configuracao)
            .AddInfrastructurePluggy()
            .AddWorker()
            // Como na API dos testes: as repetições dos 5xx continuam, sem a espera entre elas.
            .ConfigureAll<HttpStandardResilienceOptions>(opcoes => opcoes.Retry.Delay = TimeSpan.Zero);

        return servicos.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    private async Task<NpgsqlConnection> AbrirConexaoAsync()
    {
        NpgsqlConnection conexao = new(ConexaoDoContainer);
        await conexao.OpenAsync();
        return conexao;
    }
}
