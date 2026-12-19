using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using CSharpFunctionalExtensions;
using LoteConta = (ControleFinanceiro.Domain.Contas.ContaObtida Conta, ControleFinanceiro.Domain.Importacoes.ImportacaoExtrato Importacao, System.Collections.Generic.IReadOnlyList<ControleFinanceiro.Domain.Transacoes.TransacaoConta> Transacoes);

namespace ControleFinanceiro.Application.Importacoes;

/// <summary>
/// O que a importação de um extrato faz depois de lido da fonte: obtém a conta, ou a cria com o banco, o tipo e o final
/// do extrato quando o usuário não a tem, o que é a primeira conferência, porque a conta de outro tipo é recusada e sem
/// ela não há lote; registra a importação, monta o lote, confere que
/// toda categoria do banco do extrato já é alias, conta os textos de beneficiário sem alias e
/// acrescenta só as transações novas, junto com a importação e a conta criada. O <see cref="AplicarAsync"/> deixa tudo no escopo sem
/// gravar, para a prévia que descarta o escopo; o <see cref="ImportarAsync"/> grava num commit só. Nada é gravado quando
/// o resultado é de erro.
/// </summary>
public sealed class ImportacaoExtratoAppService
{
    private readonly IContaRepository _contaRepository;
    private readonly IBeneficiarioRepository _beneficiarioRepository;
    private readonly ICategoriaDespesaRepository _categoriaDespesaRepository;
    private readonly ITransacaoContaRepository _transacaoContaRepository;
    private readonly IImportacaoExtratoRepository _importacaoExtratoRepository;
    private readonly TimeProvider _timeProvider;
    private readonly IUnitOfWork _unitOfWork;

    public ImportacaoExtratoAppService(
        IContaRepository contaRepository,
        IBeneficiarioRepository beneficiarioRepository,
        ICategoriaDespesaRepository categoriaDespesaRepository,
        ITransacaoContaRepository transacaoContaRepository,
        IImportacaoExtratoRepository importacaoExtratoRepository,
        TimeProvider timeProvider,
        IUnitOfWork unitOfWork)
    {
        _contaRepository = contaRepository;
        _beneficiarioRepository = beneficiarioRepository;
        _categoriaDespesaRepository = categoriaDespesaRepository;
        _transacaoContaRepository = transacaoContaRepository;
        _importacaoExtratoRepository = importacaoExtratoRepository;
        _timeProvider = timeProvider;
        _unitOfWork = unitOfWork;
    }

    /// <summary>Aplica a importação e grava, num commit só, se nada falhar.</summary>
    /// <param name="idUsuario">Um usuário que existe.</param>
    public async Task<Result<ExtratoImportadoDto, Erro>> ImportarAsync(
        IdUsuario idUsuario,
        Extrato extrato,
        CancellationToken ct)
    {
        return await AplicarAsync(idUsuario, extrato, ct)
            .Tap(() => _unitOfWork.CommitAsync(ct));
    }

    /// <summary>
    /// Obtém ou cria a conta, registra a importação e monta o lote; só acrescenta ao escopo se nenhum deles falhar. Não grava.
    /// </summary>
    /// <param name="idUsuario">Um usuário que existe.</param>
    public async Task<Result<ExtratoImportadoDto, Erro>> AplicarAsync(
        IdUsuario idUsuario,
        Extrato extrato,
        CancellationToken ct)
    {
        IReadOnlyList<ContaBancaria> contasDoUsuario = await _contaRepository.ListarAsync(ct);
        IReadOnlyList<Beneficiario> beneficiariosDoUsuario = await _beneficiarioRepository.ListarAsync(ct);
        IReadOnlyList<CategoriaDespesa> categoriasDoUsuario = await _categoriaDespesaRepository.ListarAsync(ct);
        int beneficiariosSemAlias = AliasesBeneficiarioPendentesService.Listar(idUsuario, beneficiariosDoUsuario, extrato.Lancamentos).Count;

        return await ContaBancariaFactory
            .ObterOuCriar(idUsuario, contasDoUsuario, extrato.Banco, extrato.TipoConta, extrato.SufixoConta)
            .Bind(conta => MontarLote(idUsuario, categoriasDoUsuario, extrato, conta))
            .Map(lote => AcrescentarAsync(extrato, beneficiariosSemAlias, lote, ct));
    }

    /// <summary>Registra a importação do extrato na conta e monta o lote das transações ligadas a ela.</summary>
    private Result<LoteConta, Erro> MontarLote(
        IdUsuario idUsuario,
        IReadOnlyList<CategoriaDespesa> categoriasDoUsuario,
        Extrato extrato,
        ContaObtida conta)
    {
        ImportacaoExtrato importacao = ImportacaoFactory.Registrar(
            conta.Conta,
            extrato.Periodo,
            extrato.Lancamentos.Count,
            _timeProvider.GetUtcNow());

        return LoteTransacoesContaFactory
            .Criar(idUsuario, categoriasDoUsuario, conta.Conta, importacao, extrato.Lancamentos)
            .Map(transacoes => (conta, importacao, transacoes));
    }

    private async Task<ExtratoImportadoDto> AcrescentarAsync(
        Extrato extrato,
        int beneficiariosSemAlias,
        LoteConta lote,
        CancellationToken ct)
    {
        ((ContaBancaria conta, bool contaCriada), ImportacaoExtrato importacao, IReadOnlyList<TransacaoConta> transacoes) = lote;

        Maybe<ImportacaoExtrato> importacaoAnterior = await _importacaoExtratoRepository.ObterMaisRecenteAsync(importacao.IdConta, ct);

        // A consulta vai ao banco: traz só o que já estava gravado, e não as novas que o AdicionarNovasAsync
        // acrescenta ao escopo.
        IReadOnlyList<TransacaoConta> transacoesPeriodo = await _transacaoContaRepository.ListarNoPeriodoAsync(conta.Id, extrato.Periodo, ct);

        if (contaCriada)
            await _contaRepository.AdicionarAsync(conta, ct);

        await _importacaoExtratoRepository.AdicionarAsync(importacao, ct);
        IReadOnlyList<TransacaoConta> novas = await _transacaoContaRepository.AdicionarNovasAsync(transacoes, ct);

        return new ExtratoImportadoDto(
            importacao.Id,
            conta.Id,
            conta.Banco,
            conta.Sufixo,
            contaCriada,
            extrato.Periodo,
            importacao.Lidas,
            novas.Count,
            importacao.Lidas - novas.Count,
            beneficiariosSemAlias,
            importacao.PeriodoNaoImportado(importacaoAnterior),
            ConferenciaSomaPeriodo.Conferir(extrato, transacoesPeriodo, novas));
    }
}
