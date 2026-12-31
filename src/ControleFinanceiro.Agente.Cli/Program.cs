using ControleFinanceiro.Agente;
using ControleFinanceiro.Agente.Avaliacao;
using ControleFinanceiro.Agente.Cli;
using ControleFinanceiro.Agente.Options;
using ControleFinanceiro.Agente.Vinculacao;
using ControleFinanceiro.Application.Conciliacao;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Observabilidade;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

// dotnet run --project src/ControleFinanceiro.Agente.Cli -- <mes> <ano> concilia o mês, e
// dotnet run --project src/ControleFinanceiro.Agente.Cli -- avaliar <mes> <ano> [<mesFinal> <anoFinal>] avalia o agente
// sobre os meses já conciliados, sem gravar nada. Os dois rodam a partir da raiz do repositório, de onde parte o caminho
// do servidor publicado no appsettings.Development.json.
Result<ArgumentosConsole> argumentos = ArgumentosConsole.Ler(args);
if (argumentos.IsFailure)
{
    await Console.Error.WriteLineAsync(argumentos.Error);
    return 2;
}

// Os argumentos não vão à configuração: são os meses e os anos, e não pares chave=valor.
HostApplicationBuilder builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    ContentRootPath = AppContext.BaseDirectory,
});

// Fora de Development, o host não carrega o appsettings.Development.json nem os User Secrets, onde fica a
// Anthropic:ApiKey, e o agente só roda na máquina de desenvolvimento. As variáveis de ambiente vêm depois para
// continuarem vencendo os dois.
builder.Configuration
    .AddJsonFile("appsettings.Development.json", optional: true)
    .AddUserSecrets<Program>(optional: true)
    .AddEnvironmentVariables();

// Sem logger ainda, a configuração inválida do log sai no stderr, como a das opções.
IReadOnlyList<string> falhasLog = ConfiguracaoLog.Falhas(builder.Configuration);
if (falhasLog.Count > 0)
{
    foreach (string falha in falhasLog)
        await Console.Error.WriteLineAsync(falha);

    return 1;
}

// O stdout é das linhas JSON: o appsettings.json manda o log para o stderr e para um arquivo na pasta do host.
builder.AddLogging();

try
{
    builder.Services
        .AddAgente()
        .AddTransient<IDestinoSugestoes, DestinoSugestoesConsole>()
        .AddTransient<IDestinoVinculos, DestinoVinculosConsole>()
        .AddTransient<IConfirmacaoVinculo, ConfirmacaoVinculoConsole>();

    using IHost host = builder.Build();
    using CancellationTokenSource cancelamento = new();
    Console.CancelKeyPress += (_, evento) =>
    {
        evento.Cancel = true;
        cancelamento.Cancel();
    };

    try
    {
        await host.StartAsync(cancelamento.Token);
    }
    catch (Exception excecao) when (FalhasConfiguracao(excecao).Length > 0)
    {
        foreach (string falha in FalhasConfiguracao(excecao))
            await Console.Error.WriteLineAsync(falha);

        return 1;
    }

    Periodo periodo = argumentos.Value.Periodo;
    Result resultado = argumentos.Value.EhAvaliacao
        ? await AvaliarAsync(host.Services, periodo, cancelamento.Token)
        : await ConciliarAsync(host.Services, periodo.Inicio, cancelamento.Token);

    await host.StopAsync(CancellationToken.None);

    if (resultado.IsFailure)
    {
        await Console.Error.WriteLineAsync(resultado.Error);
        return 1;
    }

    return 0;
}
catch (Exception excecao)
{
    builder.RegistrarFalhaFatal(excecao, "O agente de conciliação terminou com uma exceção.");
    throw;
}
finally
{
    await builder.FecharLogAsync();
}

// Com mais de uma seção inválida, a partida junta as falhas num AggregateException.
static string[] FalhasConfiguracao(Exception excecao)
{
    IEnumerable<Exception> excecoes = excecao is AggregateException agregada ? agregada.InnerExceptions : [excecao];
    return excecoes
        .OfType<OptionsValidationException>()
        .SelectMany(validacao => validacao.Failures)
        .ToArray();
}

// As sugestões saem durante a conversa, e os vínculos, quando gravados, pelos destinos do console; aqui, só o relato.
static async Task<Result> ConciliarAsync(IServiceProvider servicos, MesReferencia mes, CancellationToken cancellationToken)
{
    return await servicos
        .GetRequiredService<AgenteConciliacao>()
        .ConciliarAsync(mes, cancellationToken)
        .Tap(resultado => Console.Out.WriteLineAsync(SaidaConsole.Linha(resultado)));
}

// As linhas de cada mês saem assim que ele termina, para não se perderem se um mês seguinte falhar. A falha para o
// período, que já não teria o total.
static async Task<Result> AvaliarAsync(IServiceProvider servicos, Periodo periodo, CancellationToken cancellationToken)
{
    AvaliacaoConciliacao avaliacao = servicos.GetRequiredService<AvaliacaoConciliacao>();
    string modelo = servicos.GetRequiredService<IOptions<AgenteOptions>>().Value.Modelo;
    IReadOnlyList<MesReferencia> meses = MesReferencia.Entre(periodo);
    List<RelatorioAvaliacao> relatorios = [];

    foreach (MesReferencia mes in meses)
    {
        Result<RelatorioAvaliacao> relatorio = await avaliacao.AvaliarAsync(mes, cancellationToken);
        if (relatorio.IsFailure)
            return Result.Failure($"A avaliação de {mes} falhou: {relatorio.Error}");

        foreach (TransacaoAvaliada transacao in relatorio.Value.Transacoes)
            await Console.Out.WriteLineAsync(SaidaConsole.Linha(transacao));

        await Console.Out.WriteLineAsync(SaidaConsole.Linha(relatorio.Value, [mes], modelo));
        relatorios.Add(relatorio.Value);
    }

    if (meses.Count > 1)
        await Console.Out.WriteLineAsync(SaidaConsole.Linha(RelatorioAvaliacao.Somar(relatorios), meses, modelo));

    return Result.Success();
}
