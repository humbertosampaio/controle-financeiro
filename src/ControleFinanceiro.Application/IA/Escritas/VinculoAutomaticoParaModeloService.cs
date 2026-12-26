using ControleFinanceiro.Application.Despesas;
using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Transacoes;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;

namespace ControleFinanceiro.Application.IA.Escritas;

/// <summary>
/// O vínculo que o agente faz sem perguntar ao usuário, já como tipo de saída. A regra, com a trava objetiva, é a do
/// <see cref="VinculoAutomaticoService"/>, refeita aqui sobre o que está gravado, e a compra do cartão que a fatura já
/// estornou deixa a despesa estornada. Não grava: quem commita é a ferramenta, quando o vínculo não falhou. A recusa vai
/// ao log.
/// </summary>
public sealed class VinculoAutomaticoParaModeloService
{
    private readonly CargaVinculoParaModeloService _cargaVinculoParaModeloService;
    private readonly DisputaVinculoParaModeloService _disputaVinculoParaModeloService;
    private readonly IBeneficiarioRepository _beneficiarios;
    private readonly ConciliacaoEstornosAppService _conciliacaoEstornosAppService;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<VinculoAutomaticoParaModeloService> _logger;

    public VinculoAutomaticoParaModeloService(
        CargaVinculoParaModeloService cargaVinculoParaModeloService,
        DisputaVinculoParaModeloService disputaVinculoParaModeloService,
        IBeneficiarioRepository beneficiarios,
        ConciliacaoEstornosAppService conciliacaoEstornosAppService,
        TimeProvider timeProvider,
        ILogger<VinculoAutomaticoParaModeloService> logger)
    {
        _cargaVinculoParaModeloService = cargaVinculoParaModeloService;
        _disputaVinculoParaModeloService = disputaVinculoParaModeloService;
        _beneficiarios = beneficiarios;
        _conciliacaoEstornosAppService = conciliacaoEstornosAppService;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <param name="idTransacao">Um id que não é de transação vira erro, e não exceção.</param>
    /// <param name="idDespesa">Um id que não é de despesa vira erro, e não exceção.</param>
    /// <param name="confianca">A confiança da sugestão, pelo nome.</param>
    /// <param name="criterios">Os critérios da sugestão, pelo nome.</param>
    public async Task<VinculoParaModelo> VincularAutomaticamenteAsync(
        Guid idTransacao,
        Guid idDespesa,
        string confianca,
        IEnumerable<string> criterios,
        CancellationToken cancellationToken)
    {
        return await _cargaVinculoParaModeloService
            .CarregarAsync(idTransacao, idDespesa, cancellationToken)
            .Bind(agregados => VinculoAutomaticoInformado
                .Ler(agregados.Transacao.Id, confianca, criterios, _timeProvider.GetUtcNow())
                .Bind(registro => VincularAsync(agregados, registro, cancellationToken)))
            .Match(
                vinculo => vinculo,
                erro =>
                {
                    _logger.LogWarning("Vínculo automático recusado: {Mensagem}", erro.Mensagem);
                    return VinculoParaModelo.Falha(erro);
                });
    }

    private async Task<Result<VinculoParaModelo, ErroParaModelo>> VincularAsync(
        AgregadosVinculo agregados,
        VinculoAutomatico registro,
        CancellationToken cancellationToken)
    {
        (Transacao transacao, Despesa despesa, Maybe<Despesa> despesaQueUsaATransacao, CartoesUsuario cartoesUsuario) = agregados;

        // O Value é seguro: a FK garante o beneficiário da despesa, que é do mesmo usuário.
        Maybe<Beneficiario> beneficiario = await _beneficiarios.ObterAsync(despesa.IdBeneficiario, cancellationToken);
        DisputaVinculoMes disputa = await _disputaVinculoParaModeloService.CarregarAsync(transacao.MesDespesa, cancellationToken);

        return await VinculoAutomaticoService
            .Vincular(
                transacao,
                despesa,
                beneficiario.Value,
                disputa.SaidasLivres,
                disputa.DespesasPendentes,
                despesaQueUsaATransacao,
                cartoesUsuario,
                registro)
            .MapError(ErrosParaModelo.De)
            .Tap(() => ConciliarEstornosAsync(transacao, cancellationToken))
            .Map(() => VinculoParaModelo.De(transacao, despesa, refazVinculoDesfeito: false));
    }

    /// <summary>Só a compra do cartão tem estorno: a saída da conta não muda nada para a conciliação.</summary>
    private async Task ConciliarEstornosAsync(Transacao transacao, CancellationToken cancellationToken)
    {
        if (transacao is TransacaoCartao)
            await _conciliacaoEstornosAppService.ConciliarAsync(transacao.IdUsuario, despesasNovas: [], cancellationToken);
    }
}
