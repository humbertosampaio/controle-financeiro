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
using ParceladasCriadas = (
    System.Collections.Generic.IReadOnlyList<ControleFinanceiro.Domain.Despesas.DespesaParcelada> Novas,
    int ParcelasVinculadas,
    ControleFinanceiro.Domain.Transacoes.TransacaoCartao[] ComprasNovas);

namespace ControleFinanceiro.Application.Despesas;

/// <summary>
/// Cria as despesas do cartão que esperavam o alias de um beneficiário, como a importação as teria criado, vincula às
/// parcelas as saídas parceladas que ainda não têm vínculo, registra nas cobranças os estornos que esperavam a despesa e liga as
/// compras às recorrentes, pelo <see cref="LigacaoRecorrenteAppService"/>, e repete o pagamento das faturas já
/// pagas, pelo <see cref="RepeticaoPagamentoFaturaAppService"/>. O estorno vem antes do pagamento, que não paga a despesa
/// estornada.
/// As adiadas são as das compras do alias, e as parceladas, as das compras de todos os aliases do beneficiário. Tudo altera
/// só despesas. Chamar de novo não duplica: só entra a compra ainda sem despesa.
/// </summary>
public sealed class DespesasCartaoAliasAppService
{
    private readonly IBeneficiarioRepository _beneficiarioRepository;
    private readonly ICategoriaDespesaRepository _categoriaDespesaRepository;
    private readonly ICartaoRepository _cartaoRepository;
    private readonly IDespesaRepository _despesaRepository;
    private readonly IImportacaoFaturaRepository _importacaoFaturaRepository;
    private readonly ITransacaoCartaoRepository _transacaoCartaoRepository;
    private readonly LigacaoRecorrenteAppService _ligacaoRecorrenteAppService;
    private readonly RepeticaoPagamentoFaturaAppService _repeticaoPagamentoFaturaAppService;

    public DespesasCartaoAliasAppService(
        IBeneficiarioRepository beneficiarioRepository,
        ICategoriaDespesaRepository categoriaDespesaRepository,
        ICartaoRepository cartaoRepository,
        IDespesaRepository despesaRepository,
        IImportacaoFaturaRepository importacaoFaturaRepository,
        ITransacaoCartaoRepository transacaoCartaoRepository,
        LigacaoRecorrenteAppService ligacaoRecorrenteAppService,
        RepeticaoPagamentoFaturaAppService repeticaoPagamentoFaturaAppService)
    {
        _beneficiarioRepository = beneficiarioRepository;
        _categoriaDespesaRepository = categoriaDespesaRepository;
        _cartaoRepository = cartaoRepository;
        _despesaRepository = despesaRepository;
        _importacaoFaturaRepository = importacaoFaturaRepository;
        _transacaoCartaoRepository = transacaoCartaoRepository;
        _ligacaoRecorrenteAppService = ligacaoRecorrenteAppService;
        _repeticaoPagamentoFaturaAppService = repeticaoPagamentoFaturaAppService;
    }

    /// <summary>Não faz nada quando o beneficiário não existe mais ou não tem mais o alias.</summary>
    public async Task<DespesasCartaoAliasDto> CriarAsync(IdUsuario idUsuario, IdBeneficiario idBeneficiario, Alias alias, CancellationToken ct)
    {
        Maybe<Beneficiario> beneficiario = await _beneficiarioRepository.ObterAsync(idBeneficiario, ct);
        if (beneficiario.HasNoValue || !beneficiario.Value.PossuiAlias(alias))
            return DespesasCartaoAliasDto.Nenhuma;

        IReadOnlyList<CategoriaDespesa> categorias = await _categoriaDespesaRepository.ListarAsync(ct);
        CartoesUsuario cartoes = await _cartaoRepository.ListarAsync(ct);
        IReadOnlyList<DespesaAdiada> adiadas = await _despesaRepository.ListarAdiadasAsync(ct);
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
        await _despesaRepository.AdicionarAsync(adiadasNovas, ct);

        ParceladasCriadas parceladasCriadas = await CriarParceladasAsync(
            idUsuario,
            beneficiario.Value,
            categorias,
            cartoes,
            importacoesFatura,
            saidasAlias,
            ct);

        Despesa[] despesasNovas = adiadasNovas.Concat<Despesa>(parceladasCriadas.Novas).ToArray();
        LigacaoRecorrenteDto ligacao = await _ligacaoRecorrenteAppService.RegistrarEstornosELigarAsync(idUsuario, despesasNovas, ct);
        RepeticaoPagamentoFaturaDto pagamentosFatura = await _repeticaoPagamentoFaturaAppService.RepetirAsync(
            cartoes,
            saidasAlias.Union(parceladasCriadas.ComprasNovas),
            despesasNovas,
            ct);

        return new DespesasCartaoAliasDto(
            adiadasNovas.Count,
            parceladasCriadas.Novas.Count,
            parceladasCriadas.ParcelasVinculadas,
            ligacao.EstornosComCobranca,
            ligacao.ComprasLigadas,
            pagamentosFatura);
    }

    /// <summary>
    /// Cria as parceladas que faltam ao beneficiário e vincula às parcelas as saídas que esperavam o alias e as das outras
    /// faturas de cada compra. O alias pode não criar despesa e ainda assim liberar parcelas: a compra já tem a dela, criada
    /// por outro alias do beneficiário. Sem parcela paga entre as saídas do alias, não há o que criar nem vincular.
    /// </summary>
    /// <returns>
    /// As compras novas são as que cobraram as despesas novas: elas podem ser de outro alias, numa fatura que as saídas do
    /// alias não trazem.
    /// </returns>
    private async Task<ParceladasCriadas> CriarParceladasAsync(
        IdUsuario idUsuario,
        Beneficiario beneficiario,
        IReadOnlyList<CategoriaDespesa> categorias,
        CartoesUsuario cartoes,
        IReadOnlyList<ImportacaoFatura> importacoesFatura,
        IReadOnlyList<TransacaoCartao> saidasAlias,
        CancellationToken ct)
    {
        if (!saidasAlias.Any(t => t.EhParcelaPaga))
            return (Novas: [], ParcelasVinculadas: 0, ComprasNovas: []);

        IReadOnlyList<DespesaParcelada> existentes = await _despesaRepository.ListarParceladasAsync(ct);
        IReadOnlyList<TransacaoCartao> transacoesParceladas = await _transacaoCartaoRepository.ListarParceladasAsync(ct);
        IReadOnlyList<Beneficiario> beneficiarios = await _beneficiarioRepository.ListarAsync(ct);

        IReadOnlyList<DespesaParcelada> novas = DespesaParceladaFactory.CriarDoBeneficiario(
            idUsuario,
            beneficiario,
            categorias,
            cartoes,
            existentes,
            importacoesFatura,
            transacoesParceladas);
        await _despesaRepository.AdicionarAsync(novas, ct);

        DespesaParcelada[] todas = existentes.Concat(novas).ToArray();
        int parcelasVinculadas = ConciliacaoParcelasService.Conciliar(idUsuario, beneficiarios, todas, transacoesParceladas).Vinculadas.Count;

        HashSet<IdTransacao> transacoesCobrancaNovas = novas.SelectMany(d => d.TransacoesCobranca).ToHashSet();
        TransacaoCartao[] comprasNovas = transacoesParceladas.Where(t => transacoesCobrancaNovas.Contains(t.Id)).ToArray();

        return (novas, parcelasVinculadas, comprasNovas);
    }
}
