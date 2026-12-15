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
/// Cria as despesas do cartão que esperavam o alias de um beneficiário, como a importação as teria criado, e liga às
/// parcelas novas as saídas parceladas das outras faturas, num commit só. Chamar de novo não duplica: só entra a compra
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
    private readonly IUnitOfWork _unitOfWork;

    public DespesasCartaoAliasAppService(
        IBeneficiarioRepository beneficiarioRepository,
        ICategoriaDespesaRepository categoriaDespesaRepository,
        ICartaoRepository cartaoRepository,
        IDespesaRepository despesaRepository,
        IImportacaoFaturaRepository importacaoFaturaRepository,
        ITransacaoCartaoRepository transacaoCartaoRepository,
        IUnitOfWork unitOfWork)
    {
        _beneficiarioRepository = beneficiarioRepository;
        _categoriaDespesaRepository = categoriaDespesaRepository;
        _cartaoRepository = cartaoRepository;
        _despesaRepository = despesaRepository;
        _importacaoFaturaRepository = importacaoFaturaRepository;
        _transacaoCartaoRepository = transacaoCartaoRepository;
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
        int parcelasLigadas = await ConciliarAsync(idUsuario, parceladas, parceladasNovas, ct);

        await _unitOfWork.CommitAsync(ct);

        return new DespesasCartaoAliasDto(adiadasNovas.Count, parceladasNovas.Count, parcelasLigadas);
    }

    /// <summary>
    /// Liga às parcelas das despesas novas as saídas das outras faturas da compra. Sem parcelada nova, não há o que ligar:
    /// a conciliação de cada fatura importada já ligou o resto.
    /// </summary>
    private async Task<int> ConciliarAsync(
        IdUsuario idUsuario,
        IReadOnlyList<DespesaParcelada> parceladas,
        IReadOnlyList<DespesaParcelada> parceladasNovas,
        CancellationToken ct)
    {
        if (parceladasNovas.Count == 0)
            return 0;

        IReadOnlyList<TransacaoCartao> transacoesParceladas = await _transacaoCartaoRepository.ListarParceladasAsync(ct);
        DespesaParcelada[] todas = parceladas.Concat(parceladasNovas).ToArray();

        return ConciliacaoParcelasService.Conciliar(idUsuario, todas, transacoesParceladas).Vinculadas;
    }
}
