using ControleFinanceiro.Application.Conciliacao;
using ControleFinanceiro.Application.Despesas;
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
/// aplicada em memória nas duas, e a compra do cartão que a fatura já estornou deixa a despesa estornada. A confirmação,
/// chamada depois que o usuário aprova o resumo no cliente, refaz o vínculo do zero e falha se o resumo recalculado não
/// for o que ele aprovou. Nenhuma das duas grava: quem commita é a ferramenta de confirmação, quando ela não falhou, e sem
/// o commit as mudanças em memória morrem com o escopo da requisição. A confirmação recusada vai ao log, e a prévia
/// recusada, não.
/// </summary>
public sealed class VinculoParaModeloService
{
    private readonly CargaVinculoParaModeloService _cargaVinculoParaModeloService;
    private readonly IVisaoConciliacao _visaoConciliacao;
    private readonly ConciliacaoEstornosAppService _conciliacaoEstornosAppService;
    private readonly ILogger<VinculoParaModeloService> _logger;

    public VinculoParaModeloService(
        CargaVinculoParaModeloService cargaVinculoParaModeloService,
        IVisaoConciliacao visaoConciliacao,
        ConciliacaoEstornosAppService conciliacaoEstornosAppService,
        ILogger<VinculoParaModeloService> logger)
    {
        _cargaVinculoParaModeloService = cargaVinculoParaModeloService;
        _visaoConciliacao = visaoConciliacao;
        _conciliacaoEstornosAppService = conciliacaoEstornosAppService;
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
                vinculo => vinculo,
                erro =>
                {
                    _logger.LogWarning("Confirmação do vínculo recusada: {Mensagem}", erro.Mensagem);
                    return VinculoParaModelo.Falha(erro);
                });
    }

    private async Task<Result<VinculoParaModelo, ErroParaModelo>> AplicarAsync(
        Guid idTransacao,
        Guid idDespesa,
        bool refazerVinculoDesfeito,
        CancellationToken cancellationToken)
    {
        return await _cargaVinculoParaModeloService
            .CarregarAsync(idTransacao, idDespesa, cancellationToken)
            .Bind(agregados => VincularAsync(agregados, refazerVinculoDesfeito, cancellationToken));
    }

    private async Task<Result<VinculoParaModelo, ErroParaModelo>> VincularAsync(
        AgregadosVinculo agregados,
        bool refazerVinculoDesfeito,
        CancellationToken cancellationToken)
    {
        (Transacao transacao, Despesa despesa, Maybe<Despesa> despesaQueUsaGravada, CartoesUsuario cartoesUsuario) = agregados;
        Maybe<Despesa> despesaQueUsaATransacao = _visaoConciliacao.PrepararVinculo(transacao, despesa, despesaQueUsaGravada);

        return await VinculoTransacaoService
            .Vincular(
                transacao,
                despesa,
                despesaQueUsaATransacao,
                cartoesUsuario,
                refazerVinculoDesfeito || _visaoConciliacao.IgnoraVinculosDesfeitos)
            .MapError(ErrosParaModelo.De)
            .Tap(() => ConciliarEstornosAsync(transacao, cancellationToken))
            .Map(vinculo => VinculoParaModelo.De(transacao, despesa, vinculo.RefezVinculoDesfeito));
    }

    /// <summary>Só a compra do cartão tem estorno: a saída da conta não muda nada para a conciliação.</summary>
    private async Task ConciliarEstornosAsync(Transacao transacao, CancellationToken cancellationToken)
    {
        if (transacao is TransacaoCartao)
            await _conciliacaoEstornosAppService.ConciliarAsync(transacao.IdUsuario, despesasNovas: [], cancellationToken);
    }
}
