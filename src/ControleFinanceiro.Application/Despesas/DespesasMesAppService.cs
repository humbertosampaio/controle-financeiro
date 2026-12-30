using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.Despesas;

/// <summary>
/// As despesas de um mês, gravadas e projetadas, pelo <see cref="ProjecaoDespesasRecorrentesService"/>. É por aqui que se
/// consultam as despesas do mês, porque o repositório só conhece as gravadas. Consultar não grava nada: a projetada só é
/// gravada pelo <see cref="AdicionarProjetadaAsync"/>.
/// </summary>
public sealed class DespesasMesAppService
{
    private readonly IUsuarioAtual _usuarioAtual;
    private readonly IDespesaRecorrenteRepository _despesaRecorrenteRepository;
    private readonly ICartaoRepository _cartaoRepository;
    private readonly IDespesaRepository _despesaRepository;
    private readonly IImportacaoFaturaRepository _importacaoFaturaRepository;
    private readonly IPagamentoFaturaRepository _pagamentoFaturaRepository;

    public DespesasMesAppService(
        IUsuarioAtual usuarioAtual,
        IDespesaRecorrenteRepository despesaRecorrenteRepository,
        ICartaoRepository cartaoRepository,
        IDespesaRepository despesaRepository,
        IImportacaoFaturaRepository importacaoFaturaRepository,
        IPagamentoFaturaRepository pagamentoFaturaRepository)
    {
        _usuarioAtual = usuarioAtual;
        _despesaRecorrenteRepository = despesaRecorrenteRepository;
        _cartaoRepository = cartaoRepository;
        _despesaRepository = despesaRepository;
        _importacaoFaturaRepository = importacaoFaturaRepository;
        _pagamentoFaturaRepository = pagamentoFaturaRepository;
    }

    public async Task<DespesasMes> ListarAsync(MesReferencia mesReferencia, CancellationToken ct)
    {
        PagamentosFaturas pagamentosFaturas = await _pagamentoFaturaRepository.ListarAsync(ct);

        return await ListarAsync(mesReferencia, pagamentosFaturas, ct);
    }

    /// <summary>
    /// As despesas do mês pelos pagamentos de fatura que quem chama já tem em memória, com o que mudou neles e ainda não foi
    /// gravado.
    /// </summary>
    /// <param name="pagamentosFaturas">Todos os pagamentos de fatura do usuário atual.</param>
    public async Task<DespesasMes> ListarAsync(MesReferencia mesReferencia, PagamentosFaturas pagamentosFaturas, CancellationToken ct)
    {
        IReadOnlyList<DespesaRecorrente> recorrentes = await _despesaRecorrenteRepository.ListarAsync(ct);
        CartoesUsuario cartoes = await _cartaoRepository.ListarAsync(ct);
        IReadOnlyList<Despesa> gravadasMes = await _despesaRepository.ListarGravadasDoMesAsync(mesReferencia, ct);
        IReadOnlyList<ImportacaoFatura> importacoesFaturaMes = await _importacaoFaturaRepository.ListarEmAsync(mesReferencia, ct);

        return ProjecaoDespesasRecorrentesService.ProjetarMes(
            _usuarioAtual.Id,
            recorrentes,
            cartoes,
            gravadasMes,
            importacoesFaturaMes,
            pagamentosFaturas,
            mesReferencia);
    }

    /// <summary>A despesa com o id entre as do mês, gravada ou projetada; vazio quando ela não é do mês.</summary>
    public async Task<Maybe<DespesaMes>> ObterAsync(IdDespesa idDespesa, MesReferencia mesReferencia, CancellationToken ct)
    {
        DespesasMes despesasMes = await ListarAsync(mesReferencia, ct);

        return despesasMes.Obter(idDespesa);
    }

    /// <summary>
    /// Inclui a despesa projetada entre as gravadas, com o mesmo id, e não faz nada com a que já está gravada. Quem chama a
    /// vincula antes, porque só o vínculo a grava, e depois confirma a unidade de trabalho.
    /// </summary>
    /// <returns>A despesa incluída, ou nenhuma, quando ela já estava gravada.</returns>
    public async Task<IReadOnlyList<Despesa>> AdicionarProjetadaAsync(DespesaMes despesaMes, CancellationToken ct)
    {
        if (despesaMes is not DespesaMesProjetada projetada)
            return [];

        await _despesaRepository.AdicionarAsync([projetada.Despesa], ct);

        return [projetada.Despesa];
    }
}
