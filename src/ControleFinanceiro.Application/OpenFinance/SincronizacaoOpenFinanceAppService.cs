using ControleFinanceiro.Application.Importacoes;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;

namespace ControleFinanceiro.Application.OpenFinance;

/// <summary>
/// A sincronização com o Open Finance. Monta a <see cref="JanelaSincronizacao"/>, que confere o período escolhido quando
/// há um, lista as conexões configuradas, confere a autorização, o consentimento e a atualização de cada uma e
/// sincroniza as contas delas pelo <see cref="SincronizacaoContaAppService"/> e depois os cartões pelo
/// <see cref="SincronizacaoCartaoAppService"/>, todos com a mesma janela. As contas e os cartões da conexão com a
/// autorização expirada não são lidos. Cada conta e cada fatura é gravada no seu commit, e a recusa de uma não impede as
/// outras. Falha, sem gravar nada, quando o período escolhido termina depois de hoje ou a listagem das conexões falha.
/// O relato vai ao log aqui, pelo <see cref="RelatoSincronizacaoLog"/>, seja quem for que chame: os avisos e as recusas
/// de cada conexão quando ela termina, e as contagens ou a falha no fim.
/// </summary>
public sealed class SincronizacaoOpenFinanceAppService
{
    private readonly IFonteOpenFinance _fonteOpenFinance;
    private readonly SincronizacaoContaAppService _sincronizacaoContaAppService;
    private readonly SincronizacaoCartaoAppService _sincronizacaoCartaoAppService;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SincronizacaoOpenFinanceAppService> _logger;

    public SincronizacaoOpenFinanceAppService(
        IFonteOpenFinance fonteOpenFinance,
        SincronizacaoContaAppService sincronizacaoContaAppService,
        SincronizacaoCartaoAppService sincronizacaoCartaoAppService,
        TimeProvider timeProvider,
        ILogger<SincronizacaoOpenFinanceAppService> logger)
    {
        _fonteOpenFinance = fonteOpenFinance;
        _sincronizacaoContaAppService = sincronizacaoContaAppService;
        _sincronizacaoCartaoAppService = sincronizacaoCartaoAppService;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <param name="idUsuario">Um usuário que existe.</param>
    /// <param name="periodoEscolhido">O período de todas as contas e cartões, no lugar do padrão de cada um; nada para o padrão.</param>
    public async Task<Result<SincronizacaoDto, FalhaSincronizacao>> SincronizarAsync(
        IdUsuario idUsuario,
        Maybe<Periodo> periodoEscolhido,
        CancellationToken ct)
    {
        DateOnly hoje = _timeProvider.GetUtcNow().ToDateOnly();

        return await JanelaSincronizacao
            .Criar(hoje, periodoEscolhido)
            .MapError(FalhaSincronizacao.De)
            .Bind(janela => SincronizarConexoesAsync(idUsuario, janela, ct))
            .Tap(sincronizacao => RelatoSincronizacaoLog.RegistrarContagens(_logger, sincronizacao))
            .TapError(falha => RelatoSincronizacaoLog.RegistrarFalha(_logger, falha));
    }

    private Task<Result<SincronizacaoDto, FalhaSincronizacao>> SincronizarConexoesAsync(
        IdUsuario idUsuario,
        JanelaSincronizacao janela,
        CancellationToken ct)
    {
        return _fonteOpenFinance
            .ListarConexoesAsync(ct)
            .MapError(FalhaSincronizacao.De)
            .Map(conexoes => SincronizarCadaConexaoAsync(idUsuario, janela, conexoes, ct));
    }

    private async Task<SincronizacaoDto> SincronizarCadaConexaoAsync(
        IdUsuario idUsuario,
        JanelaSincronizacao janela,
        IReadOnlyList<ConexaoOpenFinance> conexoes,
        CancellationToken ct)
    {
        List<ConexaoSincronizadaDto> sincronizadas = [];

        foreach (ConexaoOpenFinance conexao in conexoes)
        {
            Result autorizacao = conexao.ConferirAutorizacao();
            IReadOnlyList<ContaSincronizadaDto> contas = autorizacao.IsSuccess
                ? await SincronizarContasAsync(idUsuario, janela, conexao, ct)
                : [];
            IReadOnlyList<CartaoSincronizadoDto> cartoes = autorizacao.IsSuccess
                ? await SincronizarCartoesAsync(idUsuario, janela, conexao, ct)
                : [];
            ConexaoSincronizadaDto sincronizada = new(
                conexao,
                autorizacao,
                conexao.ConferirConsentimento(janela.Hoje),
                conexao.ConferirAtualizacao(),
                contas,
                cartoes);
            RelatoSincronizacaoLog.RegistrarConexao(_logger, sincronizada);
            sincronizadas.Add(sincronizada);
        }

        return new SincronizacaoDto(sincronizadas);
    }

    private async Task<IReadOnlyList<ContaSincronizadaDto>> SincronizarContasAsync(
        IdUsuario idUsuario,
        JanelaSincronizacao janela,
        ConexaoOpenFinance conexao,
        CancellationToken ct)
    {
        List<ContaSincronizadaDto> sincronizadas = [];

        foreach (ContaOpenFinance conta in conexao.Contas)
        {
            Result<ExtratoImportadoDto, RecusaOrigemDto> importacao = await _sincronizacaoContaAppService.ImportarAsync(idUsuario, janela, conta, ct);
            sincronizadas.Add(new ContaSincronizadaDto(conta, importacao));
        }

        return sincronizadas;
    }

    private async Task<IReadOnlyList<CartaoSincronizadoDto>> SincronizarCartoesAsync(
        IdUsuario idUsuario,
        JanelaSincronizacao janela,
        ConexaoOpenFinance conexao,
        CancellationToken ct)
    {
        List<CartaoSincronizadoDto> sincronizados = [];

        foreach (CartaoOpenFinance cartao in conexao.Cartoes)
        {
            Result<FaturasCartaoDto, RecusaOrigemDto> leitura = await _sincronizacaoCartaoAppService.ImportarAsync(idUsuario, janela, cartao, ct);
            sincronizados.Add(new CartaoSincronizadoDto(cartao, leitura));
        }

        return sincronizados;
    }
}
