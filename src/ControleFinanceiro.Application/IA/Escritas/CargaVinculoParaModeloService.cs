using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.IA.Escritas;

/// <summary>
/// Carrega, pelos ids que vêm do modelo ou do agente, o que a regra do vínculo precisa. Os repositórios enxergam só o
/// usuário atual, então despesa ou transação de outro usuário é tratada como inexistente.
/// </summary>
public sealed class CargaVinculoParaModeloService
{
    private readonly ITransacaoRepository _transacoes;
    private readonly IDespesaRepository _despesas;
    private readonly ITransferenciaPropriaRepository _transferenciasProprias;
    private readonly IEmpresaRepository _empresas;
    private readonly ICartaoRepository _cartoes;

    public CargaVinculoParaModeloService(
        ITransacaoRepository transacoes,
        IDespesaRepository despesas,
        ITransferenciaPropriaRepository transferenciasProprias,
        IEmpresaRepository empresas,
        ICartaoRepository cartoes)
    {
        _transacoes = transacoes;
        _despesas = despesas;
        _transferenciasProprias = transferenciasProprias;
        _empresas = empresas;
        _cartoes = cartoes;
    }

    /// <param name="idTransacao">Um id que não é de transação vira erro, e não exceção.</param>
    /// <param name="idDespesa">Um id que não é de despesa vira erro, e não exceção.</param>
    public async Task<Result<AgregadosVinculo, ErroParaModelo>> CarregarAsync(
        Guid idTransacao,
        Guid idDespesa,
        CancellationToken cancellationToken)
    {
        Maybe<Transacao> transacao = await ObterTransacaoAsync(idTransacao, cancellationToken);
        if (transacao.HasNoValue)
            return ErrosParaModelo.Consulta.TransacaoNaoEncontrada;

        Maybe<Despesa> despesa = await ObterDespesaAsync(idDespesa, cancellationToken);
        if (despesa.HasNoValue)
            return ErrosParaModelo.Consulta.DespesaNaoEncontrada;

        Maybe<Despesa> despesaQueUsaATransacao = await _despesas.ObterQueUsaAsync(transacao.Value, cancellationToken);
        TransferenciasProprias transferenciasProprias = await _transferenciasProprias.ListarAsync(cancellationToken);
        EmpresasUsuario empresasUsuario = await _empresas.ListarAsync(cancellationToken);
        CartoesUsuario cartoesUsuario = await _cartoes.ListarAsync(cancellationToken);

        return new AgregadosVinculo(
            transacao.Value,
            despesa.Value,
            despesaQueUsaATransacao,
            transferenciasProprias,
            empresasUsuario,
            cartoesUsuario);
    }

    private async Task<Maybe<Transacao>> ObterTransacaoAsync(Guid idTransacao, CancellationToken cancellationToken)
    {
        if (!IdTransacao.TryFrom(idTransacao, out IdTransacao id))
            return Maybe<Transacao>.None;

        return await _transacoes.ObterAsync(id, cancellationToken);
    }

    private async Task<Maybe<Despesa>> ObterDespesaAsync(Guid idDespesa, CancellationToken cancellationToken)
    {
        if (!IdDespesa.TryFrom(idDespesa, out IdDespesa id))
            return Maybe<Despesa>.None;

        return await _despesas.ObterAsync(id, cancellationToken);
    }
}
