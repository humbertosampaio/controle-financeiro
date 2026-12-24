using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Application.Importacoes;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.OpenFinance;

/// <summary>
/// A sincronização de um cartão do Open Finance: pede à <see cref="JanelaSincronizacao"/> o período das faturas, lê as
/// faturas fechadas desse período pela <see cref="IFonteOpenFinance"/>, pula as já importadas
/// (<see cref="FaturasNaoImportadasService"/>) e entrega cada fatura nova ao <see cref="ImportacaoFaturaAppService"/>, em
/// ordem de vencimento, com todas as faturas lidas para a estimativa do ciclo dos cartões novos. Cada fatura é gravada
/// numa transação só dela, e a recusa de uma não impede as outras. No fim, confere o total de todas as faturas lidas,
/// novas e já importadas, pelo <see cref="ConferenciaTotalFaturaAppService"/>.
/// </summary>
/// <remarks>
/// A recusa de uma fatura desfaz a transação dela e esquece o que ficou rastreado no escopo, inclusive o papel que a
/// conta-cartão da fonte trocou: sem isso, o principal rebaixado em favor de um cartão novo, que não é gravado, iria no
/// commit seguinte e deixaria o banco sem principal. A fatura seguinte relê os cartões e aplica de novo o papel da fonte.
/// </remarks>
public sealed class SincronizacaoCartaoAppService
{
    private readonly ICartaoRepository _cartaoRepository;
    private readonly IImportacaoFaturaRepository _importacaoFaturaRepository;
    private readonly IFonteOpenFinance _fonteOpenFinance;
    private readonly ImportacaoFaturaAppService _importacaoFaturaAppService;
    private readonly ConferenciaTotalFaturaAppService _conferenciaTotalFaturaAppService;
    private readonly IUnitOfWork _unitOfWork;

    public SincronizacaoCartaoAppService(
        ICartaoRepository cartaoRepository,
        IImportacaoFaturaRepository importacaoFaturaRepository,
        IFonteOpenFinance fonteOpenFinance,
        ImportacaoFaturaAppService importacaoFaturaAppService,
        ConferenciaTotalFaturaAppService conferenciaTotalFaturaAppService,
        IUnitOfWork unitOfWork)
    {
        _cartaoRepository = cartaoRepository;
        _importacaoFaturaRepository = importacaoFaturaRepository;
        _fonteOpenFinance = fonteOpenFinance;
        _importacaoFaturaAppService = importacaoFaturaAppService;
        _conferenciaTotalFaturaAppService = conferenciaTotalFaturaAppService;
        _unitOfWork = unitOfWork;
    }

    /// <summary>
    /// Lê as faturas fechadas do cartão, grava cada uma ainda não importada e confere o total de todas. Falha, sem gravar
    /// nada, só quando a leitura falha; a recusa de uma fatura vai no relato dela, e o total que não fecha é só um aviso.
    /// </summary>
    /// <param name="idUsuario">Um usuário que existe.</param>
    public async Task<Result<FaturasCartaoDto, RecusaOrigemDto>> ImportarAsync(
        IdUsuario idUsuario,
        JanelaSincronizacao janela,
        CartaoOpenFinance cartao,
        CancellationToken ct)
    {
        Periodo periodo = janela.ObterPeriodoCartao();

        return await _fonteOpenFinance
            .LerFaturasFechadasAsync(cartao, periodo, ct)
            .MapError(RecusaOrigemDto.De)
            .Map(faturas => ImportarNovasEConferirAsync(idUsuario, cartao, periodo, faturas, ct));
    }

    /// <param name="faturas">As faturas lidas da fonte, em ordem de vencimento.</param>
    private async Task<FaturasCartaoDto> ImportarNovasEConferirAsync(
        IdUsuario idUsuario,
        CartaoOpenFinance cartao,
        Periodo periodo,
        IReadOnlyList<FaturaOpenFinance> faturas,
        CancellationToken ct)
    {
        CartoesUsuario cartoes = await _cartaoRepository.ListarAsync(ct);
        IReadOnlyList<ImportacaoFatura> importacoesFatura = await _importacaoFaturaRepository.ListarAsync(ct);
        IReadOnlyList<FaturaOpenFinance> novas = FaturasNaoImportadasService.Listar(idUsuario, faturas, cartoes, importacoesFatura);
        List<FaturaSincronizadaDto> sincronizadas = [];

        foreach (FaturaOpenFinance fatura in novas)
        {
            Result<FaturaImportadaDto, RecusaOrigemDto> importacao = await ImportarFaturaAsync(idUsuario, cartao, faturas, fatura, ct);
            sincronizadas.Add(new FaturaSincronizadaDto(fatura.Vencimento, importacao));
        }

        // Relê os cartões e as importações: as novas mudaram os dois, e a recusa de uma fatura esquece o que estava rastreado.
        IReadOnlyList<DiferencaTotalFatura> diferencasTotal = await _conferenciaTotalFaturaAppService.ConferirAsync(idUsuario, faturas, ct);

        return new FaturasCartaoDto(periodo, faturas.Count - novas.Count, sincronizadas, diferencasTotal);
    }

    /// <summary>Grava a fatura numa transação só dela, desfeita na recusa.</summary>
    private async Task<Result<FaturaImportadaDto, RecusaOrigemDto>> ImportarFaturaAsync(
        IdUsuario idUsuario,
        CartaoOpenFinance cartao,
        IReadOnlyList<FaturaOpenFinance> faturas,
        FaturaOpenFinance fatura,
        CancellationToken ct)
    {
        await using IUnitOfWorkTransaction transacao = await _unitOfWork.BeginTransactionAsync(ct);

        Result<FaturaImportadaDto, Erro> importacao = await _importacaoFaturaAppService.ImportarAsync(idUsuario, cartao, faturas, fatura, ct);

        if (importacao.IsSuccess)
            await transacao.CommitAsync(ct);
        else
            await transacao.RollbackAsync(ct);

        return importacao.MapError(RecusaOrigemDto.De);
    }
}
