using AutoFixture;
using CliWrap;
using CliWrap.Buffered;
using ControleFinanceiro.AppHost.Resources;
using ControleFinanceiro.Application;
using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Infrastructure.Persistence;
using ControleFinanceiro.Tests.Shared.AutoFixture;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Client;
using Npgsql;
using NSubstitute;
using Respawn;
using Testcontainers.PostgreSql;

namespace ControleFinanceiro.Mcp.Tests.Infraestrutura;

/// <summary>
/// Sobe um Postgres descartável, aplica as migrations reais, cadastra o usuário do servidor e inicia o processo real
/// dele, como um cliente MCP faria. A conexão e o usuário vão por variável de ambiente, que vence os User Secrets: nenhum
/// teste chega ao banco local, com dados reais. Sem Docker, a fixture falha e os testes falham junto: não são pulados.
/// </summary>
public sealed class ServidorMcpFixture : IAsyncLifetime
{
    private const string VariavelConexao = "ConnectionStrings__controlefinanceiro";
    private const string VariavelIdUsuario = "Mcp__IdUsuario";

    /// <summary>O caminho do arquivo de log, dentro do sink <c>Async</c> da chave <c>Arquivo</c> do <c>appsettings.json</c>.</summary>
    private const string VariavelCaminhoLog = "Serilog__WriteTo__Arquivo__Args__configure__0__Args__path";

    /// <summary>O endpoint do Seq, no sink <c>SeqOtlp</c> da chave <c>Seq</c> do <c>appsettings.Development.json</c>.</summary>
    private const string VariavelEndpointSeq = "Serilog__WriteTo__Seq__Args__endpoint";

    /// <summary>
    /// Vence o endpoint do Seq do desenvolvedor, que o servidor lê sempre do <c>appsettings.Development.json</c>, e não
    /// registra o sink. É um espaço, e não o texto vazio: o <see cref="Environment.SetEnvironmentVariable(string, string?)"/>
    /// apaga a variável com o vazio, e o servidor que o agente sobe pelo <see cref="AmbienteProcesso"/> voltaria ao Seq.
    /// </summary>
    private const string SemSeq = " ";

    /// <summary>A meta com que a ferramenta pede ao cliente a aprovação do usuário a cada chamada.</summary>
    public const string MetaInteracaoDoUsuario = "anthropic/requiresUserInteraction";

    /// <summary>
    /// Vence o <c>Mcp:IdUsuario</c> de um User Secret da máquina, que uma variável ausente deixaria passar, sem ser um id
    /// válido.
    /// </summary>
    private const string SemIdUsuario = "sem-usuario";

    /// <summary>
    /// Uma seção <c>Pluggy</c> fictícia, sem a qual o servidor não sobe. A <c>Url</c>, numa porta em que nada escuta, vence
    /// a dos User Secrets da máquina, e nenhuma chamada chega à Pluggy. Os índices de <c>Itens</c> além do 0 que vierem
    /// de lá continuam valendo, sem efeito pelo mesmo motivo.
    /// </summary>
    private static readonly Dictionary<string, string?> _pluggySemConexao = new()
    {
        ["Pluggy__ClientId"] = "client-id-teste",
        ["Pluggy__ClientSecret"] = "client-secret-teste",
        ["Pluggy__Itens__0"] = Guid.NewGuid().ToString(),
        ["Pluggy__Url"] = "http://127.0.0.1:1/",
    };

    private static readonly TimeSpan _tempoMaximoExecucao = TimeSpan.FromMinutes(1);

    /// <summary>
    /// As fixtures vivas, uma por coleção: a <see cref="PastaTemporaria"/> é de todas e só é apagada quando a última termina.
    /// </summary>
    private static int _quantidadeFixturesVivas;

    /// <summary>A pasta temporária dos testes, apagada no fim: recebe os logs e os diretórios de trabalho dos processos.</summary>
    public static string PastaTemporaria { get; } = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());

    /// <summary>Recebe o log de cada processo do servidor, numa pasta própria: nenhum teste grava log no bin.</summary>
    public static string PastaLogs => Path.Combine(PastaTemporaria, "logs");

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder(PostgresImagem.Completa).Build();

    private Respawner? _respawner;

    /// <summary>
    /// O servidor em modo de avaliação, iniciado na primeira chamada e dividido pelos testes da coleção: o modo não guarda
    /// estado entre chamadas, que abrem cada uma o seu escopo.
    /// </summary>
    private readonly Lazy<Task<McpClient>> _clienteAvaliacao;

    /// <summary>O servidor com a ferramenta do vínculo automático, iniciado e dividido como o da avaliação.</summary>
    private readonly Lazy<Task<McpClient>> _clienteVinculoAutomatico;

    public ServidorMcpFixture()
    {
        _clienteAvaliacao = new Lazy<Task<McpClient>>(() => IniciarClienteComFeaturesAsync(Features.ModoAvaliacao));
        _clienteVinculoAutomatico = new Lazy<Task<McpClient>>(() => IniciarClienteComFeaturesAsync(Features.VinculoAutomatico));
    }

    public static string PastaServidor => AppContext.BaseDirectory;

    public static string DllServidor => Path.Combine(PastaServidor, "ControleFinanceiro.Mcp.dll");

    public McpClient ClienteMcp { get; private set; } = null!;

    /// <summary>O usuário que o servidor da fixture enxerga, pela configuração <c>Mcp:IdUsuario</c>.</summary>
    public Usuario Usuario { get; } = new DomainFixture().Create<Usuario>();

    public string ConexaoDoContainer => _postgres.GetConnectionString();

    /// <summary>Conexão válida para uma porta em que nada escuta.</summary>
    public string ConexaoPortaFechada => new NpgsqlConnectionStringBuilder(ConexaoDoContainer) { Port = 1, Timeout = 2 }.ToString();

    public async Task InitializeAsync()
    {
        Interlocked.Increment(ref _quantidadeFixturesVivas);
        await _postgres.StartAsync();

        await using (ControleFinanceiroDbContext dbContext = CriarDbContext(Usuario.Id))
        {
            await dbContext.Database.MigrateAsync();
            await dbContext.Usuarios.AddAsync(Usuario);
            await dbContext.SaveChangesAsync();
        }

        await using NpgsqlConnection conexao = await AbrirConexaoAsync();
        _respawner = await Respawner.CreateAsync(conexao, new RespawnerOptions
        {
            DbAdapter = DbAdapter.Postgres,
            SchemasToInclude = ["public"],
            TablesToIgnore = ["__EFMigrationsHistory", "usuarios", "descontos_salariais"],
        });

        ClienteMcp = await IniciarClienteMcpAsync(ConexaoDoContainer, Usuario.Id);
    }

    /// <summary>
    /// Apaga os dados de todas as tabelas, menos as do usuário. Roda antes de cada teste, não depois: o que um teste
    /// que falhou gravou fica no banco para depuração.
    /// </summary>
    public async Task ResetarBancoAsync()
    {
        if (_respawner is null)
            throw new InvalidOperationException("O banco ainda não subiu.");

        await using NpgsqlConnection conexao = await AbrirConexaoAsync();
        await _respawner.ResetAsync(conexao);
    }

    /// <summary>Um <c>DbContext</c> no banco do container, que enxerga só os dados de <paramref name="idUsuario"/>.</summary>
    internal ControleFinanceiroDbContext CriarDbContext(IdUsuario idUsuario)
    {
        DbContextOptions<ControleFinanceiroDbContext> opcoes = new DbContextOptionsBuilder<ControleFinanceiroDbContext>()
            .UseNpgsql(ConexaoDoContainer)
            .Options;

        IUsuarioAtual usuarioAtual = Substitute.For<IUsuarioAtual>();
        usuarioAtual.Id.Returns(idUsuario);

        return new ControleFinanceiroDbContext(opcoes, usuarioAtual);
    }

    /// <summary>
    /// Inicia outro processo do servidor apontando para <paramref name="conexao"/> e faz o handshake.
    /// </summary>
    /// <param name="idUsuario">O usuário do servidor, ou nulo para iniciá-lo sem um usuário válido.</param>
    /// <param name="caminhoLog">O caminho do arquivo de log, ou nulo para uma pasta nova em <see cref="PastaLogs"/>.</param>
    public static Task<McpClient> IniciarClienteMcpAsync(string conexao, IdUsuario? idUsuario, string? caminhoLog = null)
    {
        StdioClientTransport transporte = new(new StdioClientTransportOptions
        {
            Command = "dotnet",
            Arguments = [DllServidor],
            EnvironmentVariables = AmbienteServidor(conexao, idUsuario, caminhoLog),
        });

        return McpClient.CreateAsync(transporte);
    }

    /// <summary>
    /// O servidor em modo de avaliação (<see cref="Features.ModoAvaliacao"/>), com o usuário da fixture, contra o banco do
    /// container.
    /// </summary>
    public Task<McpClient> ObterClienteAvaliacaoAsync() => _clienteAvaliacao.Value;

    /// <summary>
    /// O servidor com a <see cref="Features.VinculoAutomatico"/> ligada, como o agente o inicia quando há limiar, com o
    /// usuário da fixture, contra o banco do container.
    /// </summary>
    public Task<McpClient> ObterClienteVinculoAutomaticoAsync() => _clienteVinculoAutomatico.Value;

    /// <summary>
    /// Inicia outro processo do servidor com as features ligadas por variável de ambiente, como o agente faz, com o usuário
    /// da fixture, contra o banco do container.
    /// </summary>
    public Task<McpClient> IniciarClienteComFeaturesAsync(params string[] features)
    {
        Dictionary<string, string?> ambiente = AmbienteServidor(ConexaoDoContainer, Usuario.Id);
        foreach (string feature in features)
            ambiente[Features.ObterVariavelAmbiente(feature)] = bool.TrueString;

        return McpClient.CreateAsync(new StdioClientTransport(new StdioClientTransportOptions
        {
            Command = "dotnet",
            Arguments = [DllServidor],
            EnvironmentVariables = ambiente,
        }));
    }

    /// <summary>
    /// As variáveis de ambiente com que um processo do servidor sobe isolado: a conexão, o usuário, o log de teste, o Seq e a Pluggy vencem o <c>appsettings.Development.json</c> e os User Secrets da máquina.
    /// </summary>
    /// <param name="idUsuario">O usuário do servidor, ou nulo para iniciá-lo sem um usuário válido.</param>
    /// <param name="caminhoLog">O caminho do arquivo de log, ou nulo para uma pasta nova em <see cref="PastaLogs"/>.</param>
    /// <param name="endpointSeq">O endpoint de logs do Seq, ou nulo para não mandar o log a Seq nenhum.</param>
    public static Dictionary<string, string?> AmbienteServidor(string conexao, IdUsuario? idUsuario, string? caminhoLog = null, string? endpointSeq = null)
    {
        return ComPluggySemConexao(new Dictionary<string, string?>
        {
            ["DOTNET_ENVIRONMENT"] = "Production",
            [VariavelConexao] = conexao,
            [VariavelIdUsuario] = idUsuario?.ToString() ?? SemIdUsuario,
            [VariavelCaminhoLog] = caminhoLog ?? NovoCaminhoLog(),
            [VariavelEndpointSeq] = endpointSeq ?? SemSeq,
        });
    }

    /// <summary>
    /// Executa o servidor sem cliente MCP, com o stdin já fechado, e devolve como o processo terminou.
    /// Sem o SDK no meio, o stdout chega aqui como o processo o escreveu.
    /// </summary>
    /// <param name="caminhoLog">O caminho do arquivo de log, ou nulo para uma pasta nova em <see cref="PastaLogs"/>.</param>
    /// <param name="diretorioTrabalho">O diretório de trabalho do processo, ou nulo para o do processo de teste.</param>
    /// <param name="endpointSeq">O endpoint de logs do Seq, ou nulo para não mandar o log a Seq nenhum.</param>
    public static async Task<BufferedCommandResult> ExecutarSemClienteMcpAsync(
        string conexao,
        string? caminhoLog = null,
        string? diretorioTrabalho = null,
        string? endpointSeq = null)
    {
        using CancellationTokenSource limite = new(_tempoMaximoExecucao);

        return await Cli.Wrap("dotnet")
            .WithArguments([DllServidor])
            .WithEnvironmentVariables(AmbienteServidor(conexao, idUsuario: null, caminhoLog, endpointSeq))
            .WithWorkingDirectory(diretorioTrabalho ?? Directory.GetCurrentDirectory())
            .WithStandardInputPipe(PipeSource.Null)
            .WithValidation(CommandResultValidation.None)
            .ExecuteBufferedAsync(limite.Token);
    }

    public async Task DisposeAsync()
    {
        if (ClienteMcp is not null)
            await ClienteMcp.DisposeAsync();
        foreach (Lazy<Task<McpClient>> cliente in new[] { _clienteAvaliacao, _clienteVinculoAutomatico })
        {
            if (cliente.IsValueCreated && cliente.Value.IsCompletedSuccessfully)
                await cliente.Value.Result.DisposeAsync();
        }

        await _postgres.DisposeAsync();

        if (Interlocked.Decrement(ref _quantidadeFixturesVivas) == 0 && Directory.Exists(PastaTemporaria))
            Directory.Delete(PastaTemporaria, recursive: true);
    }

    /// <summary>Um arquivo de log numa pasta nova: o servidor da fixture segue de pé enquanto outros testes sobem o seu.</summary>
    public static string NovoCaminhoLog() => Path.Combine(PastaLogs, Guid.NewGuid().ToString(), "mcp-.log");

    private static Dictionary<string, string?> ComPluggySemConexao(Dictionary<string, string?> ambiente)
    {
        foreach ((string variavel, string? valor) in _pluggySemConexao)
            ambiente[variavel] = valor;

        return ambiente;
    }

    private async Task<NpgsqlConnection> AbrirConexaoAsync()
    {
        NpgsqlConnection conexao = new(ConexaoDoContainer);
        await conexao.OpenAsync();
        return conexao;
    }
}
