using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.Despesas;

/// <summary>
/// Cria as despesas do cartão que esperavam o alias de um beneficiário, como a importação as teria criado, liga às
/// parcelas novas as saídas parceladas das outras faturas e repete o pagamento das faturas já pagas, pelo
/// <see cref="RepeticaoPagamentoFaturaAppService"/>, num commit só. Tudo altera só despesas. Chamar de novo não duplica: só entra a compra
/// ainda sem despesa.
/// </summary>
public sealed class DespesasCartaoAliasAppService
{
    private readonly IBeneficiarioRepository _beneficiarioRepository;
    private readonly ICategoriaDespesaRepository _categoriaDespesaRepository;
    private readonly ICartaoRepository _cartaoRepository;
    private readonly IDespesaRepository _despesaRepository;
    private readonly IImportacaoFaturaRepository _importacaoFaturaRepository;
    private readonly ITransacaoCartaoRepository _transacaoCartaoRepository;
    private readonly RepeticaoPagamentoFaturaAppService _repeticaoPagamentoFaturaAppService;
    private readonly IUnitOfWork _unitOfWork;

    public DespesasCartaoAliasAppService(
        IBeneficiarioRepository beneficiarioRepository,
        ICategoriaDespesaRepository categoriaDespesaRepository,
        ICartaoRepository cartaoRepository,
        IDespesaRepository despesaRepository,
        IImportacaoFaturaRepository importacaoFaturaRepository,
        ITransacaoCartaoRepository transacaoCartaoRepository,
        RepeticaoPagamentoFaturaAppService repeticaoPagamentoFaturaAppService,
        IUnitOfWork unitOfWork)
    {
        _beneficiarioRepository = beneficiarioRepository;
        _categoriaDespesaRepository = categoriaDespesaRepository;
        _cartaoRepository = cartaoRepository;
        _despesaRepository = despesaRepository;
        _importacaoFaturaRepository = importacaoFaturaRepository;
        _transacaoCartaoRepository = transacaoCartaoRepository;
        _repeticaoPagamentoFaturaAppService = repeticaoPagamentoFaturaAppService;
        _unitOfWork = unitOfWork;
    }

    /// <summary>Não faz nada quando o beneficiário não existe mais ou não tem mais o alias.</summary>
    public async Task<DespesasCartaoAliasDto> CriarAsync(IdUsuario idUsuario, IdBeneficiario idBeneficiario, Alias alias, CancellationToken ct)
    {
        Maybe<Beneficiario> beneficiario = await _beneficiarioRepository.ObterAsync(idBeneficiario, ct);
        if (beneficiario.HasNoValue || !beneficiario.Value.PossuiAlias(alias))
            return DespesasCartaoAliasDto.Nenhuma;

        IReadOnlyList<CategoriaDespesa> categorias = await _categoriaDespesaRepository.ListarAsync(ct);
        IReadOnlyList<Cartao> cartoes = await _cartaoRepository.ListarAsync(ct);
        IReadOnlyList<DespesaAdiada> adiadas = await _despesaRepository.ListarAdiadasAsync(ct);
        IReadOnlyList<DespesaParcelada> parceladas = await _despesaRepository.ListarParceladasAsync(ct);
        IReadOnlyList<ImportacaoFatura> importacoesFatura = await _importacaoFaturaRepository.ListarAsync(ct);
        IReadOnlyList<TransacaoCartao> saidasAlias = await _transacaoCartaoRepository.ListarSaidasAsync(alias, ct);

        IReadOnlyList<DespesaAdiada> adiadasNovas = DespesaAdiadaFactory.CriarDoAlias(
            idUsuario,
            beneficiario.Value,
            alias,
            categorias,
            cartoes,
            adiadas,
            importacoesFatura,
            saidasAlias);
        IReadOnlyList<DespesaParcelada> parceladasNovas = DespesaParceladaFactory.CriarDoAlias(
            idUsuario,
            beneficiario.Value,
            alias,
            categorias,
            cartoes,
            parceladas,
            importacoesFatura,
            saidasAlias);

        await _despesaRepository.AdicionarAsync(adiadasNovas, ct);
        await _despesaRepository.AdicionarAsync(parceladasNovas, ct);
        int parcelasLigadas = await ConciliarAsync(idUsuario, parceladas, parceladasNovas, saidasAlias, ct);
        Despesa[] despesasNovas = adiadasNovas.Concat<Despesa>(parceladasNovas).ToArray();
        RepeticaoPagamentoFaturaDto pagamentosFatura = await _repeticaoPagamentoFaturaAppService.RepetirAsync(cartoes, saidasAlias, despesasNovas, ct);

        await _unitOfWork.CommitAsync(ct);

        return new DespesasCartaoAliasDto(adiadasNovas.Count, parceladasNovas.Count, parcelasLigadas, pagamentosFatura);
    }

    /// <summary>
    /// Liga às parcelas as saídas parceladas que esperavam o alias, e às das despesas novas as saídas das outras faturas da
    /// compra. O alias pode não criar despesa e ainda assim liberar parcelas: a compra já tem a dela, criada por outro
    /// alias do beneficiário. Sem parcela paga entre as saídas do alias, não há o que ligar: a conciliação de cada fatura
    /// importada já ligou o resto.
    /// </summary>
    private async Task<int> ConciliarAsync(
        IdUsuario idUsuario,
        IReadOnlyList<DespesaParcelada> parceladas,
        IReadOnlyList<DespesaParcelada> parceladasNovas,
        IReadOnlyList<TransacaoCartao> saidasAlias,
        CancellationToken ct)
    {
        if (!saidasAlias.Any(t => t.EhParcelaPaga))
            return 0;

        IReadOnlyList<Beneficiario> beneficiarios = await _beneficiarioRepository.ListarAsync(ct);
        IReadOnlyList<TransacaoCartao> transacoesParceladas = await _transacaoCartaoRepository.ListarParceladasAsync(ct);
        DespesaParcelada[] todas = parceladas.Concat(parceladasNovas).ToArray();

        return ConciliacaoParcelasService.Conciliar(idUsuario, beneficiarios, todas, transacoesParceladas).Vinculadas;
    }
}
