using ControleFinanceiro.Application.Despesas;
using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.IA.Escritas;

/// <summary>
/// Carrega, pelos ids e pelo mês que vêm do modelo ou do agente, o que a regra do vínculo precisa. A despesa é procurada só
/// entre as do mês informado, gravadas e previstas. Os repositórios enxergam só o usuário atual, então despesa ou transação de
/// outro usuário é tratada como inexistente.
/// </summary>
public sealed class CargaVinculoParaModeloService
{
    private readonly ITransacaoRepository _transacoes;
    private readonly IDespesaRepository _despesas;
    private readonly IPagamentoFaturaRepository _pagamentosFaturas;
    private readonly ITransferenciaPropriaRepository _transferenciasProprias;
    private readonly IEmpresaRepository _empresas;
    private readonly ICartaoRepository _cartoes;
    private readonly DespesasMesAppService _despesasMesAppService;

    public CargaVinculoParaModeloService(
        ITransacaoRepository transacoes,
        IDespesaRepository despesas,
        IPagamentoFaturaRepository pagamentosFaturas,
        ITransferenciaPropriaRepository transferenciasProprias,
        IEmpresaRepository empresas,
        ICartaoRepository cartoes,
        DespesasMesAppService despesasMesAppService)
    {
        _transacoes = transacoes;
        _despesas = despesas;
        _pagamentosFaturas = pagamentosFaturas;
        _transferenciasProprias = transferenciasProprias;
        _empresas = empresas;
        _cartoes = cartoes;
        _despesasMesAppService = despesasMesAppService;
    }

    /// <param name="idTransacao">Um id que não é de transação vira erro, e não exceção.</param>
    /// <param name="idDespesa">Um id que não é de despesa vira erro, e não exceção.</param>
    /// <param name="mes">O mês da despesa. Fora de 1 a 12, vira erro, e não exceção.</param>
    /// <param name="ano">O ano do mês da despesa. Fora de 1 a 9999, vira erro, e não exceção.</param>
    public async Task<Result<AgregadosVinculo, ErroParaModelo>> CarregarAsync(
        Guid idTransacao,
        Guid idDespesa,
        int mes,
        int ano,
        CancellationToken cancellationToken)
    {
        Result<MesReferencia> mesDespesa = MesReferencia.Criar(mes, ano);
        if (mesDespesa.IsFailure)
            return ErrosParaModelo.Consulta.MesInvalido;

        Maybe<Transacao> transacao = await ObterTransacaoAsync(idTransacao, cancellationToken);
        if (transacao.HasNoValue)
            return ErrosParaModelo.Consulta.TransacaoNaoEncontrada;

        Maybe<DespesaMes> despesaMes = await ObterDespesaAsync(idDespesa, mesDespesa.Value, cancellationToken);
        if (despesaMes.HasNoValue)
            return ErrosParaModelo.Consulta.DespesaNaoEncontrada;

        Maybe<Despesa> despesaQueUsaATransacao = await _despesas.ObterQueUsaAsync(transacao.Value, cancellationToken);
        PagamentosFaturas pagamentosFaturas = await _pagamentosFaturas.ListarAsync(cancellationToken);
        TransferenciasProprias transferenciasProprias = await _transferenciasProprias.ListarAsync(cancellationToken);
        EmpresasUsuario empresasUsuario = await _empresas.ListarAsync(cancellationToken);
        CartoesUsuario cartoesUsuario = await _cartoes.ListarAsync(cancellationToken);

        return new AgregadosVinculo(
            transacao.Value,
            despesaMes.Value,
            despesaQueUsaATransacao,
            pagamentosFaturas,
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

    private async Task<Maybe<DespesaMes>> ObterDespesaAsync(Guid idDespesa, MesReferencia mesDespesa, CancellationToken cancellationToken)
    {
        if (!IdDespesa.TryFrom(idDespesa, out IdDespesa id))
            return Maybe<DespesaMes>.None;

        return await _despesasMesAppService.ObterAsync(id, mesDespesa, cancellationToken);
    }
}
