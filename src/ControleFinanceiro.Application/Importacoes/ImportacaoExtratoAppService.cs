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
using LoteConta = (ControleFinanceiro.Domain.Contas.ContaBancaria Conta, ControleFinanceiro.Domain.Importacoes.ImportacaoExtrato Importacao, System.Collections.Generic.IReadOnlyList<ControleFinanceiro.Domain.Transacoes.TransacaoConta> Transacoes);

namespace ControleFinanceiro.Application.Importacoes;

/// <summary>
/// O que a importação de um extrato faz depois de ler o arquivo, em qualquer rota: obtém ou cria a conta, registra a
/// importação, monta o lote, confere que toda categoria do banco do arquivo já é alias, conta os textos de beneficiário
/// sem alias e acrescenta só as transações novas, junto com a conta nova e a importação. O <see cref="AplicarAsync"/> deixa tudo
/// no escopo sem gravar, para a prévia que descarta o escopo; o <see cref="ImportarAsync"/> grava num commit só. Nada é
/// gravado quando o resultado é de erro.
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
        LayoutArquivoImportacao layout,
        Extrato extrato,
        CancellationToken ct)
    {
        return await AplicarAsync(idUsuario, layout, extrato, ct)
            .Tap(() => _unitOfWork.CommitAsync(ct));
    }

    /// <summary>
    /// Obtém a conta, registra a importação e monta o lote; só acrescenta ao escopo se nenhum deles falhar. Não grava.
    /// </summary>
    /// <param name="idUsuario">Um usuário que existe.</param>
    public async Task<Result<ExtratoImportadoDto, Erro>> AplicarAsync(
        IdUsuario idUsuario,
        LayoutArquivoImportacao layout,
        Extrato extrato,
        CancellationToken ct)
    {
        IReadOnlyList<ContaBancaria> contasDoUsuario = await _contaRepository.ListarAsync(ct);
        IReadOnlyList<Beneficiario> beneficiariosDoUsuario = await _beneficiarioRepository.ListarAsync(ct);
        IReadOnlyList<CategoriaDespesa> categoriasDoUsuario = await _categoriaDespesaRepository.ListarAsync(ct);
        int beneficiariosSemAlias = AliasesBeneficiarioPendentesService.Listar(idUsuario, beneficiariosDoUsuario, extrato.Lancamentos).Count;

        return await ContaBancariaFactory
            .ObterOuCriar(idUsuario, contasDoUsuario, extrato.Banco, extrato.TipoConta, extrato.SufixoConta)
            .Bind(conta => MontarLote(idUsuario, categoriasDoUsuario, layout, extrato, conta))
            .Map(lote => AcrescentarAsync(extrato, contasDoUsuario, beneficiariosSemAlias, lote, ct));
    }

    /// <summary>Registra a importação do arquivo na conta e monta o lote das transações ligadas a ela.</summary>
    private Result<LoteConta, Erro> MontarLote(
        IdUsuario idUsuario,
        IReadOnlyList<CategoriaDespesa> categoriasDoUsuario,
        LayoutArquivoImportacao layout,
        Extrato extrato,
        ContaBancaria conta)
    {
        ImportacaoExtrato importacao = ImportacaoArquivoFactory.Registrar(
            conta,
            layout,
            extrato.Periodo,
            extrato.Lancamentos.Count,
            _timeProvider.GetUtcNow());

        return LoteTransacoesContaFactory
            .Criar(idUsuario, categoriasDoUsuario, conta, importacao, extrato.Lancamentos)
            .Map(transacoes => (conta, importacao, transacoes));
    }

    private async Task<ExtratoImportadoDto> AcrescentarAsync(
        Extrato extrato,
        IReadOnlyList<ContaBancaria> contasDoUsuario,
        int beneficiariosSemAlias,
        LoteConta lote,
        CancellationToken ct)
    {
        (ContaBancaria conta, ImportacaoExtrato importacao, IReadOnlyList<TransacaoConta> transacoes) = lote;

        Maybe<ImportacaoExtrato> importacaoAnterior = await _importacaoExtratoRepository.ObterMaisRecenteAsync(importacao.IdConta, ct);

        // Lidas antes de adicionar as novas: a consulta só traz o que já estava gravado.
        IReadOnlyList<TransacaoConta> transacoesPeriodo = await _transacaoContaRepository.ListarNoPeriodoAsync(conta.Id, extrato.Periodo, ct);

        bool contaNova = !contasDoUsuario.Contains(conta);
        if (contaNova)
            await _contaRepository.AdicionarAsync(conta, ct);

        await _importacaoExtratoRepository.AdicionarAsync(importacao, ct);
        IReadOnlyList<TransacaoConta> novas = await _transacaoContaRepository.AdicionarNovasAsync(transacoes, ct);

        return new ExtratoImportadoDto(
            importacao.Id,
            conta.Id,
            contaNova,
            conta.Banco,
            conta.Tipo,
            conta.Sufixo,
            extrato.Periodo,
            importacao.Lidas,
            novas.Count,
            importacao.Lidas - novas.Count,
            beneficiariosSemAlias,
            importacao.PeriodoNaoImportado(importacaoAnterior),
            ConferenciaSomaPeriodo.Conferir(extrato, transacoesPeriodo, novas));
    }
}
