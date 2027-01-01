using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;

namespace ControleFinanceiro.Application.Transferencias;

/// <summary>
/// Os candidatos a transferência entre contas próprias do usuário atual, pelo
/// <see cref="CandidatosTransferenciaPropriaService"/>, calculados na hora sobre todas as transações de conta gravadas.
/// Nada é gravado.
/// </summary>
public sealed class CandidatosTransferenciaPropriaAppService
{
    private readonly IContaRepository _contaRepository;
    private readonly ITransacaoContaRepository _transacaoContaRepository;
    private readonly IDespesaRepository _despesaRepository;
    private readonly IPagamentoFaturaRepository _pagamentoFaturaRepository;
    private readonly ITransferenciaPropriaRepository _transferenciaPropriaRepository;
    private readonly IEmpresaRepository _empresaRepository;

    public CandidatosTransferenciaPropriaAppService(
        IContaRepository contaRepository,
        ITransacaoContaRepository transacaoContaRepository,
        IDespesaRepository despesaRepository,
        IPagamentoFaturaRepository pagamentoFaturaRepository,
        ITransferenciaPropriaRepository transferenciaPropriaRepository,
        IEmpresaRepository empresaRepository)
    {
        _contaRepository = contaRepository;
        _transacaoContaRepository = transacaoContaRepository;
        _despesaRepository = despesaRepository;
        _pagamentoFaturaRepository = pagamentoFaturaRepository;
        _transferenciaPropriaRepository = transferenciaPropriaRepository;
        _empresaRepository = empresaRepository;
    }

    /// <summary>Os candidatos que o <see cref="CandidatosTransferenciaPropriaService"/> aponta, conclusivos ou não.</summary>
    public async Task<IReadOnlyList<CandidatoTransferenciaPropriaDto>> ListarAsync(CancellationToken ct)
    {
        ContasUsuario contasUsuario = await _contaRepository.ListarAsync(ct);
        IReadOnlyList<TransacaoConta> transacoesConta = await _transacaoContaRepository.ListarAsync(ct);
        IdTransacao[] idsSaidas = transacoesConta.Where(t => t.EhSaida).Select(t => t.Id).ToArray();
        IReadOnlyList<Despesa> despesasPagas = await _despesaRepository.ListarPagasPorAsync(idsSaidas, ct);
        PagamentosFaturas pagamentosFaturas = await _pagamentoFaturaRepository.ListarAsync(ct);
        TransferenciasProprias transferencias = await _transferenciaPropriaRepository.ListarAsync(ct);
        EmpresasUsuario empresasUsuario = await _empresaRepository.ListarAsync(ct);

        Dictionary<IdTransacao, TransacaoConta> transacoesPorId = transacoesConta.ToDictionary(t => t.Id);

        return CandidatosTransferenciaPropriaService
            .Apontar(
                contasUsuario,
                transacoesConta,
                despesasPagas,
                pagamentosFaturas,
                transferencias,
                empresasUsuario)
            .Select(candidato => new CandidatoTransferenciaPropriaDto(
                candidato,
                transacoesPorId[candidato.Par.IdSaida],
                transacoesPorId[candidato.Par.IdEntrada]))
            .ToArray();
    }
}
