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
    private readonly TimeProvider _timeProvider;

    public BalancoMensalAppService(
        DespesasMesAppService despesasMesAppService,
        ITransacaoContaRepository transacaoContaRepository,
        ITransferenciaPropriaRepository transferenciaPropriaRepository,
        IEmpresaRepository empresaRepository,
        TimeProvider timeProvider)
    {
        _despesasMesAppService = despesasMesAppService;
        _transacaoContaRepository = transacaoContaRepository;
        _transferenciaPropriaRepository = transferenciaPropriaRepository;
        _empresaRepository = empresaRepository;
        _timeProvider = timeProvider;
    }

    public async Task<BalancoMensal> ObterAsync(MesReferencia mesReferencia, CancellationToken ct)
    {
        MesReferencia mesCorrente = _timeProvider.GetUtcNow().ToDateOnly();
        DespesasMes despesasMes = await _despesasMesAppService.ListarAsync(mesReferencia, ct);
        IReadOnlyList<TransacaoConta> transacoesContaMes = await _transacaoContaRepository.ListarDoMesAsync(mesReferencia, ct);
        List<TransacaoConta> transacoesContaMesesReferencia = await ListarTransacoesContaMesesReferenciaAsync(mesReferencia, mesCorrente, ct);
        TransferenciasProprias transferencias = await _transferenciaPropriaRepository.ListarAsync(ct);
        EmpresasUsuario empresasUsuario = await _empresaRepository.ListarAsync(ct);

        return BalancoMensalService.Calcular(
            despesasMes,
            mesCorrente,
            transacoesContaMes,
            transacoesContaMesesReferencia,
            transferencias,
            empresasUsuario);
    }

    private async Task<List<TransacaoConta>> ListarTransacoesContaMesesReferenciaAsync(
        MesReferencia mesReferencia,
        MesReferencia mesCorrente,
        CancellationToken ct)
    {
        List<TransacaoConta> transacoesConta = [];

        foreach (MesReferencia mes in PrevisaoReceitaService.ListarMesesReferencia(mesReferencia, mesCorrente))
            transacoesConta.AddRange(await _transacaoContaRepository.ListarDoMesAsync(mes, ct));

        return transacoesConta;
    }
}
