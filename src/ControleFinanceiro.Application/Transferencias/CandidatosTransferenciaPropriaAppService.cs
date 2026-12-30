using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.Transferencias;

/// <summary>
/// Os candidatos a transferência entre contas próprias do usuário atual, pelo
/// <see cref="CandidatosTransferenciaPropriaService"/>, calculados na hora sobre todas as transações de conta gravadas.
/// Nada é gravado.
/// </summary>
public sealed class CandidatosTransferenciaPropriaAppService
{
    private readonly IUsuarioAtual _usuarioAtual;
    private readonly IUsuarioRepository _usuarioRepository;
    private readonly ITransacaoContaRepository _transacaoContaRepository;
    private readonly IDespesaRepository _despesaRepository;
    private readonly IPagamentoFaturaRepository _pagamentoFaturaRepository;
    private readonly ITransferenciaPropriaRepository _transferenciaPropriaRepository;
    private readonly IEmpresaRepository _empresaRepository;

    public CandidatosTransferenciaPropriaAppService(
        IUsuarioAtual usuarioAtual,
        IUsuarioRepository usuarioRepository,
        ITransacaoContaRepository transacaoContaRepository,
        IDespesaRepository despesaRepository,
        IPagamentoFaturaRepository pagamentoFaturaRepository,
        ITransferenciaPropriaRepository transferenciaPropriaRepository,
        IEmpresaRepository empresaRepository)
    {
        _usuarioAtual = usuarioAtual;
        _usuarioRepository = usuarioRepository;
        _transacaoContaRepository = transacaoContaRepository;
        _despesaRepository = despesaRepository;
        _pagamentoFaturaRepository = pagamentoFaturaRepository;
        _transferenciaPropriaRepository = transferenciaPropriaRepository;
        _empresaRepository = empresaRepository;
    }

    /// <summary>Todo par possível, conclusivo ou não.</summary>
    /// <exception cref="InvalidOperationException">
    /// Quando o usuário atual não existe: é bug, porque nenhuma operação apaga usuário.
    /// </exception>
    public async Task<IReadOnlyList<CandidatoTransferenciaPropriaDto>> ListarAsync(CancellationToken ct)
    {
        Maybe<Usuario> usuario = await _usuarioRepository.ObterPorIdAsync(_usuarioAtual.Id, ct);
        IReadOnlyList<TransacaoConta> transacoesConta = await _transacaoContaRepository.ListarAsync(ct);
        IdTransacao[] idsSaidas = transacoesConta.Where(t => t.EhSaida).Select(t => t.Id).ToArray();
        IReadOnlyList<Despesa> despesasPagas = await _despesaRepository.ListarPagasPorAsync(idsSaidas, ct);
        PagamentosFaturas pagamentosFaturas = await _pagamentoFaturaRepository.ListarAsync(ct);
        TransferenciasProprias transferencias = await _transferenciaPropriaRepository.ListarAsync(ct);
        EmpresasUsuario empresasUsuario = await _empresaRepository.ListarAsync(ct);

        Dictionary<IdTransacao, TransacaoConta> transacoesPorId = transacoesConta.ToDictionary(t => t.Id);

        return CandidatosTransferenciaPropriaService
            .Apontar(
                usuario.GetValueOrThrow(new InvalidOperationException("O usuário atual não existe.")),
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
