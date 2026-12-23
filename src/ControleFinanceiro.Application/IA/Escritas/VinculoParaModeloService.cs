using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Application.Conciliacao;
using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Transacoes;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;

namespace ControleFinanceiro.Application.IA.Escritas;

/// <summary>
/// O vínculo que o modelo pede, já como tipo de saída, em duas etapas. A regra é a do <see cref="VinculoTransacaoService"/>,
/// aplicada em memória nas duas: a prévia nunca grava, e a confirmação, chamada depois que o usuário aprova o resumo no
/// cliente, refaz o vínculo do zero e só grava se o resumo recalculado for o que ele aprovou. Sem gravação, as mudanças em
/// memória morrem com o escopo da requisição. Os repositórios enxergam só o usuário atual, então despesa ou transação de
/// outro usuário é tratada como inexistente. A confirmação recusada vai ao log, e a prévia recusada, não.
/// </summary>
public sealed class VinculoParaModeloService
{
    private readonly ITransacaoRepository _transacoes;
    private readonly IDespesaRepository _despesas;
    private readonly ICartaoRepository _cartoes;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IVisaoConciliacao _visaoConciliacao;
    private readonly ILogger<VinculoParaModeloService> _logger;

    public VinculoParaModeloService(
        ITransacaoRepository transacoes,
        IDespesaRepository despesas,
        ICartaoRepository cartoes,
        IUnitOfWork unitOfWork,
        IVisaoConciliacao visaoConciliacao,
        ILogger<VinculoParaModeloService> logger)
    {
        _transacoes = transacoes;
        _despesas = despesas;
        _cartoes = cartoes;
        _unitOfWork = unitOfWork;
        _visaoConciliacao = visaoConciliacao;
        _logger = logger;
    }

    /// <param name="idTransacao">Vem do modelo: um id que não é de transação vira erro, e não exceção.</param>
    /// <param name="idDespesa">Vem do modelo: um id que não é de despesa vira erro, e não exceção.</param>
    /// <param name="refazerVinculoDesfeito">Se o usuário pediu para refazer o vínculo que ele desfez, que sem isso é erro.</param>
    public async Task<VinculoParaModelo> PreverAsync(
        Guid idTransacao,
        Guid idDespesa,
        bool refazerVinculoDesfeito,
        CancellationToken cancellationToken)
    {
        return await AplicarAsync(idTransacao, idDespesa, refazerVinculoDesfeito, cancellationToken)
            .Match(previa => previa, VinculoParaModelo.Falha);
    }

    /// <summary>
    /// Refaz também o vínculo desfeito, porque o usuário aprova a chamada: o aviso faz parte do resumo, e o resumo sem ele
    /// não confere.
    /// </summary>
    /// <param name="idTransacao">Vem do modelo: um id que não é de transação vira erro, e não exceção.</param>
    /// <param name="idDespesa">Vem do modelo: um id que não é de despesa vira erro, e não exceção.</param>
    /// <param name="resumo">O resumo da prévia que o usuário aprovou, nos argumentos da chamada.</param>
    public async Task<VinculoParaModelo> ConfirmarAsync(
        Guid idTransacao,
        Guid idDespesa,
        string resumo,
        CancellationToken cancellationToken)
    {
        return await AplicarAsync(idTransacao, idDespesa, refazerVinculoDesfeito: true, cancellationToken)
            .Ensure(vinculo => vinculo.ConfereResumo(resumo), ErrosParaModelo.Vinculo.ResumoDivergente)
            .Match(
                async vinculo =>
                {
                    await _unitOfWork.CommitAsync(cancellationToken);
                    return vinculo;
                },
                erro =>
                {
                    _logger.LogWarning("Confirmação do vínculo recusada: {Mensagem}", erro.Mensagem);
                    return Task.FromResult(VinculoParaModelo.Falha(erro));
                });
    }

    private async Task<Result<VinculoParaModelo, ErroParaModelo>> AplicarAsync(
        Guid idTransacao,
        Guid idDespesa,
        bool refazerVinculoDesfeito,
        CancellationToken cancellationToken)
    {
        Maybe<Transacao> transacao = await ObterTransacaoAsync(idTransacao, cancellationToken);
        if (transacao.HasNoValue)
            return ErrosParaModelo.Consulta.TransacaoNaoEncontrada;

        Maybe<Despesa> despesa = await ObterDespesaAsync(idDespesa, cancellationToken);
        if (despesa.HasNoValue)
            return ErrosParaModelo.Consulta.DespesaNaoEncontrada;

        Maybe<Despesa> despesaQueUsaGravada = await _despesas.ObterQueUsaAsync(transacao.Value, cancellationToken);
        Maybe<Despesa> despesaQueUsaATransacao = _visaoConciliacao.PrepararVinculo(transacao.Value, despesa.Value, despesaQueUsaGravada);
        CartoesUsuario cartoesDoUsuario = await _cartoes.ListarAsync(cancellationToken);

        return VinculoTransacaoService
            .Vincular(
                transacao.Value,
                despesa.Value,
                despesaQueUsaATransacao,
                cartoesDoUsuario,
                refazerVinculoDesfeito || _visaoConciliacao.IgnoraVinculosDesfeitos)
            .MapError(ErrosParaModelo.De)
            .Map(vinculo => VinculoParaModelo.De(transacao.Value, despesa.Value, vinculo.RefezVinculoDesfeito));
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
