using ControleFinanceiro.Application.Importacoes;
using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.OpenFinance;

/// <summary>
/// A sincronização de uma conta do Open Finance: acha a conta cadastrada com o banco e o final, calcula o período pela
/// última importação dela, lê o extrato desse período pela <see cref="IFonteOpenFinance"/> e o entrega ao
/// <see cref="ImportacaoExtratoAppService"/>. A conta de outro tipo é recusada antes da leitura. O
/// <see cref="AplicarAsync"/> não grava, e o <see cref="ImportarAsync"/> grava a conta num commit só dela.
/// </summary>
public sealed class SincronizacaoContaAppService
{
    private readonly IContaRepository _contaRepository;
    private readonly IImportacaoExtratoRepository _importacaoExtratoRepository;
    private readonly IFonteOpenFinance _fonteOpenFinance;
    private readonly ImportacaoExtratoAppService _importacaoExtratoAppService;

    public SincronizacaoContaAppService(
        IContaRepository contaRepository,
        IImportacaoExtratoRepository importacaoExtratoRepository,
        IFonteOpenFinance fonteOpenFinance,
        ImportacaoExtratoAppService importacaoExtratoAppService)
    {
        _contaRepository = contaRepository;
        _importacaoExtratoRepository = importacaoExtratoRepository;
        _fonteOpenFinance = fonteOpenFinance;
        _importacaoExtratoAppService = importacaoExtratoAppService;
    }

    /// <summary>Lê o extrato da conta e o aplica ao escopo, sem gravar.</summary>
    /// <param name="idUsuario">Um usuário que existe.</param>
    /// <param name="hoje">O dia da sincronização, em que o período termina.</param>
    public Task<Result<ExtratoImportadoDto, RecusaOrigemDto>> AplicarAsync(
        IdUsuario idUsuario,
        ContaOpenFinance conta,
        DateOnly hoje,
        CancellationToken ct)
    {
        return SincronizarAsync(idUsuario, conta, hoje, _importacaoExtratoAppService.AplicarAsync, ct);
    }

    /// <summary>Lê o extrato da conta e o grava, num commit só, se nada falhar.</summary>
    /// <param name="idUsuario">Um usuário que existe.</param>
    /// <param name="hoje">O dia da sincronização, em que o período termina.</param>
    public Task<Result<ExtratoImportadoDto, RecusaOrigemDto>> ImportarAsync(
        IdUsuario idUsuario,
        ContaOpenFinance conta,
        DateOnly hoje,
        CancellationToken ct)
    {
        return SincronizarAsync(idUsuario, conta, hoje, _importacaoExtratoAppService.ImportarAsync, ct);
    }

    private async Task<Result<ExtratoImportadoDto, RecusaOrigemDto>> SincronizarAsync(
        IdUsuario idUsuario,
        ContaOpenFinance conta,
        DateOnly hoje,
        Func<IdUsuario, Extrato, CancellationToken, Task<Result<ExtratoImportadoDto, Erro>>> importar,
        CancellationToken ct)
    {
        IReadOnlyList<ContaBancaria> contas = await _contaRepository.ListarAsync(ct);

        return await ContaBancariaFactory
            .ObterDoFinal(idUsuario, contas, conta.Banco, conta.TipoConta, conta.SufixoConta)
            .MapError(RecusaOrigemDto.De)
            .Map((Maybe<ContaBancaria> contaCadastrada) => ObterUltimaImportacaoAsync(contaCadastrada, ct))
            .Map(ultimaImportacao => JanelaSincronizacaoService.ObterPeriodoConta(ultimaImportacao, hoje))
            .Bind(periodo => LerExtratoAsync(conta, periodo, ct))
            .Bind(extrato => importar(idUsuario, extrato, ct).MapError(RecusaOrigemDto.De));
    }

    /// <summary>A importação mais recente da conta; nada quando a conta ainda não está cadastrada.</summary>
    private async Task<Maybe<ImportacaoExtrato>> ObterUltimaImportacaoAsync(Maybe<ContaBancaria> contaCadastrada, CancellationToken ct)
    {
        if (!contaCadastrada.TryGetValue(out ContaBancaria? existente))
            return Maybe<ImportacaoExtrato>.None;

        return await _importacaoExtratoRepository.ObterMaisRecenteAsync(existente.Id, ct);
    }

    private Task<Result<Extrato, RecusaOrigemDto>> LerExtratoAsync(ContaOpenFinance conta, Periodo periodo, CancellationToken ct)
    {
        return _fonteOpenFinance
            .LerExtratoAsync(conta, periodo, ct)
            .MapError(RecusaOrigemDto.De);
    }
}
