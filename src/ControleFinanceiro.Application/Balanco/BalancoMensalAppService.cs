using ControleFinanceiro.Application.Despesas;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;

namespace ControleFinanceiro.Application.Balanco;

/// <summary>
/// O balanço de um mês do usuário atual, pelo <see cref="BalancoMensalService"/>. Nada é gravado. Não confere que o usuário
/// existe: sem ele, o balanço sai zerado, e quem recebe o id de fora confere antes.
/// </summary>
public sealed class BalancoMensalAppService
{
    private readonly DespesasMesAppService _despesasMesAppService;
    private readonly ITransacaoContaRepository _transacaoContaRepository;
    private readonly ITransferenciaPropriaRepository _transferenciaPropriaRepository;
    private readonly IEmpresaRepository _empresaRepository;

    public BalancoMensalAppService(
        DespesasMesAppService despesasMesAppService,
        ITransacaoContaRepository transacaoContaRepository,
        ITransferenciaPropriaRepository transferenciaPropriaRepository,
        IEmpresaRepository empresaRepository)
    {
        _despesasMesAppService = despesasMesAppService;
        _transacaoContaRepository = transacaoContaRepository;
        _transferenciaPropriaRepository = transferenciaPropriaRepository;
        _empresaRepository = empresaRepository;
    }

    public async Task<BalancoMensal> ObterAsync(MesReferencia mesReferencia, CancellationToken ct)
    {
        DespesasMes despesasMes = await _despesasMesAppService.ListarAsync(mesReferencia, ct);
        IReadOnlyList<TransacaoConta> transacoesContaMes = await _transacaoContaRepository.ListarDoMesAsync(mesReferencia, ct);
        TransferenciasProprias transferencias = await _transferenciaPropriaRepository.ListarAsync(ct);
        EmpresasUsuario empresasUsuario = await _empresaRepository.ListarAsync(ct);

        return BalancoMensalService.Calcular(despesasMes, transacoesContaMes, transferencias, empresasUsuario);
    }
}
