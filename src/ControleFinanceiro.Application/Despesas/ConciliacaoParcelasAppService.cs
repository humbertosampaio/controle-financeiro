using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Application.Despesas;

/// <summary>
/// Vincula as saídas parceladas sem vínculo às parcelas da mesma compra, inclusive as já gravadas, pelo
/// <see cref="ConciliacaoParcelasService"/>. Chamar de novo não muda o que já foi vinculado.
/// </summary>
public sealed class ConciliacaoParcelasAppService
{
    private readonly IBeneficiarioRepository _beneficiarioRepository;
    private readonly IDespesaRepository _despesaRepository;
    private readonly ITransacaoCartaoRepository _transacaoCartaoRepository;

    public ConciliacaoParcelasAppService(
        IBeneficiarioRepository beneficiarioRepository,
        IDespesaRepository despesaRepository,
        ITransacaoCartaoRepository transacaoCartaoRepository)
    {
        _beneficiarioRepository = beneficiarioRepository;
        _despesaRepository = despesaRepository;
        _transacaoCartaoRepository = transacaoCartaoRepository;
    }

    public async Task<ConciliacaoParcelas> ConciliarAsync(IdUsuario idUsuario, CancellationToken ct)
    {
        IReadOnlyList<Beneficiario> beneficiarios = await _beneficiarioRepository.ListarAsync(ct);
        IReadOnlyList<DespesaParcelada> parceladas = await _despesaRepository.ListarParceladasAsync(ct);
        IReadOnlyList<TransacaoCartao> transacoes = await _transacaoCartaoRepository.ListarParceladasAsync(ct);

        return ConciliacaoParcelasService.Conciliar(idUsuario, beneficiarios, parceladas, transacoes);
    }
}
