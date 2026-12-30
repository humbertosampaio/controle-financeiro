using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.Despesas;

/// <summary>
/// As despesas de um mês, gravadas e projetadas, pelo <see cref="ProjecaoDespesasRecorrentesService"/>. É por aqui que se
/// consultam as despesas do mês, porque o repositório só conhece as gravadas. Consultar não grava nada.
/// </summary>
public sealed class DespesasMesAppService
{
    private readonly IUsuarioAtual _usuarioAtual;
    private readonly IDespesaRecorrenteRepository _despesaRecorrenteRepository;
    private readonly ICartaoRepository _cartaoRepository;
    private readonly IDespesaRepository _despesaRepository;
    private readonly IImportacaoFaturaRepository _importacaoFaturaRepository;

    public DespesasMesAppService(
        IUsuarioAtual usuarioAtual,
        IDespesaRecorrenteRepository despesaRecorrenteRepository,
        ICartaoRepository cartaoRepository,
        IDespesaRepository despesaRepository,
        IImportacaoFaturaRepository importacaoFaturaRepository)
    {
        _usuarioAtual = usuarioAtual;
        _despesaRecorrenteRepository = despesaRecorrenteRepository;
        _cartaoRepository = cartaoRepository;
        _despesaRepository = despesaRepository;
        _importacaoFaturaRepository = importacaoFaturaRepository;
    }

    public async Task<DespesasMes> ListarAsync(MesReferencia mesReferencia, CancellationToken ct)
    {
        IReadOnlyList<DespesaRecorrente> recorrentes = await _despesaRecorrenteRepository.ListarAsync(ct);
        CartoesUsuario cartoes = await _cartaoRepository.ListarAsync(ct);
        IReadOnlyList<Despesa> gravadasMes = await _despesaRepository.ListarDoMesAsync(mesReferencia, ct);
        IReadOnlyList<ImportacaoFatura> importacoesFaturaMes = await _importacaoFaturaRepository.ListarEmAsync(mesReferencia, ct);

        return ProjecaoDespesasRecorrentesService.ProjetarMes(
            _usuarioAtual.Id,
            recorrentes,
            cartoes,
            gravadasMes,
            importacoesFaturaMes,
            mesReferencia);
    }

    /// <summary>A despesa com o id entre as do mês, gravada ou projetada; vazio quando ela não é do mês.</summary>
    public async Task<Maybe<DespesaMes>> ObterAsync(IdDespesa idDespesa, MesReferencia mesReferencia, CancellationToken ct)
    {
        DespesasMes despesasMes = await ListarAsync(mesReferencia, ct);

        return despesasMes.Obter(idDespesa);
    }
}
