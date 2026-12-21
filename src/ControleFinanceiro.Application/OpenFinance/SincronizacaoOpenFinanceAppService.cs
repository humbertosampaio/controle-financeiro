using ControleFinanceiro.Application.Importacoes;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Usuarios;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.OpenFinance;

/// <summary>
/// A sincronização com o Open Finance: lista as conexões configuradas e sincroniza cada conta delas pelo
/// <see cref="SincronizacaoContaAppService"/>, todas com o mesmo dia de hoje. Cada conta é gravada no seu commit, e a
/// recusa de uma não impede as outras. Falha só quando a listagem das conexões falha. Os cartões das conexões ficam de
/// fora.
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
    public async Task<Result<SincronizacaoDto, FalhaOpenFinance>> SincronizarAsync(IdUsuario idUsuario, CancellationToken ct)
    {
        DateOnly hoje = _timeProvider.GetUtcNow().ToDateOnly();

        return await _fonteOpenFinance
            .ListarConexoesAsync(ct)
            .Map(conexoes => SincronizarConexoesAsync(idUsuario, conexoes, hoje, ct));
    }

    private async Task<SincronizacaoDto> SincronizarConexoesAsync(
        IdUsuario idUsuario,
        IReadOnlyList<ConexaoOpenFinance> conexoes,
        DateOnly hoje,
        CancellationToken ct)
    {
        List<ConexaoSincronizadaDto> sincronizadas = [];

        foreach (ConexaoOpenFinance conexao in conexoes)
        {
            IReadOnlyList<ContaSincronizadaDto> contas = await SincronizarContasAsync(idUsuario, conexao, hoje, ct);
            sincronizadas.Add(new ConexaoSincronizadaDto(conexao, contas));
        }

        return new SincronizacaoDto(sincronizadas);
    }

    private async Task<IReadOnlyList<ContaSincronizadaDto>> SincronizarContasAsync(
        IdUsuario idUsuario,
        ConexaoOpenFinance conexao,
        DateOnly hoje,
        CancellationToken ct)
    {
        List<ContaSincronizadaDto> sincronizadas = [];

        foreach (ContaOpenFinance conta in conexao.Contas)
        {
            Result<ExtratoImportadoDto, RecusaOrigemDto> importacao = await _sincronizacaoContaAppService.ImportarAsync(idUsuario, conta, hoje, ct);
            sincronizadas.Add(new ContaSincronizadaDto(conta, importacao));
        }

        return sincronizadas;
    }
}
