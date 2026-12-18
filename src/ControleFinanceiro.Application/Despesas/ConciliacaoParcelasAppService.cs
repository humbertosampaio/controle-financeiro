using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Application.Despesas;

/// <summary>
/// Liga as saídas parceladas sem vínculo às parcelas da mesma compra, inclusive as já gravadas, pelo
/// <see cref="ConciliacaoParcelasService"/>, e grava. Chamar de novo não muda o que já foi ligado.
/// </summary>
public sealed class ConciliacaoParcelasAppService
{
    private readonly IBeneficiarioRepository _beneficiarioRepository;
    private readonly IDespesaRepository _despesaRepository;
    private readonly ITransacaoCartaoRepository _transacaoCartaoRepository;
    private readonly IUnitOfWork _unitOfWork;

    public ConciliacaoParcelasAppService(
        IBeneficiarioRepository beneficiarioRepository,
        IDespesaRepository despesaRepository,
        ITransacaoCartaoRepository transacaoCartaoRepository,
        IUnitOfWork unitOfWork)
    {
        _beneficiarioRepository = beneficiarioRepository;
        _despesaRepository = despesaRepository;
        _transacaoCartaoRepository = transacaoCartaoRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<ConciliacaoParcelas> ConciliarAsync(IdUsuario idUsuario, CancellationToken ct)
    {
        IReadOnlyList<Beneficiario> beneficiarios = await _beneficiarioRepository.ListarAsync(ct);
        IReadOnlyList<DespesaParcelada> parceladas = await _despesaRepository.ListarParceladasAsync(ct);
        IReadOnlyList<TransacaoCartao> transacoes = await _transacaoCartaoRepository.ListarParceladasAsync(ct);

        ConciliacaoParcelas conciliacao = ConciliacaoParcelasService.Conciliar(idUsuario, beneficiarios, parceladas, transacoes);

        await _unitOfWork.CommitAsync(ct);

        return conciliacao;
    }
}
