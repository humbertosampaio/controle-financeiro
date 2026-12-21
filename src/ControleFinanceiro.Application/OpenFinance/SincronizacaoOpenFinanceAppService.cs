using ControleFinanceiro.Application.Importacoes;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.OpenFinance;

/// <summary>
/// A sincronização com o Open Finance: confere o período escolhido, quando há, lista as conexões configuradas, confere a
/// autorização, o consentimento e a atualização de cada uma e sincroniza cada conta delas pelo
/// <see cref="SincronizacaoContaAppService"/>, todas com o mesmo dia de hoje e o mesmo período escolhido. As contas da
/// conexão com a autorização expirada não são lidas. Cada conta é gravada no seu commit, e a recusa de uma não impede as
/// outras. Falha, sem gravar nada, quando o período escolhido não cabe no histórico ou a listagem das conexões falha. Os
/// cartões das conexões ficam de fora.
/// </summary>
public sealed class SincronizacaoOpenFinanceAppService
{
    private readonly IFonteOpenFinance _fonteOpenFinance;
    private readonly SincronizacaoContaAppService _sincronizacaoContaAppService;
    private readonly TimeProvider _timeProvider;

    public SincronizacaoOpenFinanceAppService(
        IFonteOpenFinance fonteOpenFinance,
        SincronizacaoContaAppService sincronizacaoContaAppService,
        TimeProvider timeProvider)
    {
        _fonteOpenFinance = fonteOpenFinance;
        _sincronizacaoContaAppService = sincronizacaoContaAppService;
        _timeProvider = timeProvider;
    }

    /// <param name="idUsuario">Um usuário que existe.</param>
    /// <param name="periodoEscolhido">O período de todas as contas, no lugar do padrão de cada uma; nada para o padrão.</param>
    public async Task<Result<SincronizacaoDto, FalhaSincronizacao>> SincronizarAsync(
        IdUsuario idUsuario,
        Maybe<Periodo> periodoEscolhido,
        CancellationToken ct)
    {
        DateOnly hoje = _timeProvider.GetUtcNow().ToDateOnly();

        if (!ConferirPeriodoEscolhido(periodoEscolhido, hoje).TryGetValue(out Maybe<Periodo> periodo, out ErroPeriodoForaHistorico? erro))
            return FalhaSincronizacao.De(erro);

        return await _fonteOpenFinance
            .ListarConexoesAsync(ct)
            .MapError(FalhaSincronizacao.De)
            .Map(conexoes => SincronizarConexoesAsync(idUsuario, conexoes, periodo, hoje, ct));
    }

    /// <summary>O período escolhido, quando cabe no histórico; nada, sem falha, quando não há período escolhido.</summary>
    private static Result<Maybe<Periodo>, ErroPeriodoForaHistorico> ConferirPeriodoEscolhido(Maybe<Periodo> periodoEscolhido, DateOnly hoje)
    {
        if (!periodoEscolhido.TryGetValue(out Periodo? escolhido))
            return Maybe<Periodo>.None;

        return JanelaSincronizacaoService
            .ConferirPeriodoEscolhido(escolhido, hoje)
            .Map(conferido => (Maybe<Periodo>)conferido);
    }

    private async Task<SincronizacaoDto> SincronizarConexoesAsync(
        IdUsuario idUsuario,
        IReadOnlyList<ConexaoOpenFinance> conexoes,
        Maybe<Periodo> periodoEscolhido,
        DateOnly hoje,
        CancellationToken ct)
    {
        List<ConexaoSincronizadaDto> sincronizadas = [];

        foreach (ConexaoOpenFinance conexao in conexoes)
        {
            Result autorizacao = conexao.ConferirAutorizacao();
            IReadOnlyList<ContaSincronizadaDto> contas = autorizacao.IsSuccess
                ? await SincronizarContasAsync(idUsuario, conexao, periodoEscolhido, hoje, ct)
                : [];
            sincronizadas.Add(new ConexaoSincronizadaDto(
                conexao,
                autorizacao,
                conexao.ConferirConsentimento(hoje),
                conexao.ConferirAtualizacao(),
                contas));
        }

        return new SincronizacaoDto(sincronizadas);
    }

    private async Task<IReadOnlyList<ContaSincronizadaDto>> SincronizarContasAsync(
        IdUsuario idUsuario,
        ConexaoOpenFinance conexao,
        Maybe<Periodo> periodoEscolhido,
        DateOnly hoje,
        CancellationToken ct)
    {
        List<ContaSincronizadaDto> sincronizadas = [];

        foreach (ContaOpenFinance conta in conexao.Contas)
        {
            Result<ExtratoImportadoDto, RecusaOrigemDto> importacao =
                await _sincronizacaoContaAppService.ImportarAsync(idUsuario, conta, periodoEscolhido, hoje, ct);
            sincronizadas.Add(new ContaSincronizadaDto(conta, importacao));
        }

        return sincronizadas;
    }
}
