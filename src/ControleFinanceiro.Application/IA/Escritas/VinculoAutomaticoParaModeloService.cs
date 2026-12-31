using ControleFinanceiro.Application.Despesas;
using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;

namespace ControleFinanceiro.Application.IA.Escritas;

/// <summary>
/// O vínculo que o agente faz sem perguntar ao usuário, já como tipo de saída. A regra, com a trava objetiva, é a do
/// <see cref="VinculoAutomaticoService"/>, refeita aqui sobre as despesas do mês, gravadas e previstas, e a compra do cartão
/// que a fatura já estornou deixa a despesa estornada. A despesa só prevista é incluída entre as gravadas, e quem commita é a
/// ferramenta, quando o vínculo não falhou. A recusa vai ao log.
/// </summary>
public sealed class VinculoAutomaticoParaModeloService
{
    private readonly CargaVinculoParaModeloService _cargaVinculoParaModeloService;
    private readonly DisputaVinculoParaModeloService _disputaVinculoParaModeloService;
    private readonly IBeneficiarioRepository _beneficiarios;
    private readonly DespesasMesAppService _despesasMesAppService;
    private readonly ConciliacaoEstornosAppService _conciliacaoEstornosAppService;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<VinculoAutomaticoParaModeloService> _logger;

    public VinculoAutomaticoParaModeloService(
        CargaVinculoParaModeloService cargaVinculoParaModeloService,
        DisputaVinculoParaModeloService disputaVinculoParaModeloService,
        IBeneficiarioRepository beneficiarios,
        DespesasMesAppService despesasMesAppService,
        ConciliacaoEstornosAppService conciliacaoEstornosAppService,
        TimeProvider timeProvider,
        ILogger<VinculoAutomaticoParaModeloService> logger)
    {
        _cargaVinculoParaModeloService = cargaVinculoParaModeloService;
        _disputaVinculoParaModeloService = disputaVinculoParaModeloService;
        _beneficiarios = beneficiarios;
        _despesasMesAppService = despesasMesAppService;
        _conciliacaoEstornosAppService = conciliacaoEstornosAppService;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <param name="idTransacao">Um id que não é de transação vira erro, e não exceção.</param>
    /// <param name="idDespesa">Um id que não é de despesa vira erro, e não exceção.</param>
    /// <param name="mes">O mês da despesa. Um mês que não existe vira erro, e não exceção.</param>
    /// <param name="ano">O ano do mês da despesa.</param>
    /// <param name="confianca">A confiança da sugestão, pelo nome.</param>
    /// <param name="criterios">Os critérios da sugestão, pelo nome.</param>
    public async Task<VinculoParaModelo> VincularAutomaticamenteAsync(
        Guid idTransacao,
        Guid idDespesa,
        int mes,
        int ano,
        string confianca,
        IEnumerable<string> criterios,
        CancellationToken cancellationToken)
    {
        return await _cargaVinculoParaModeloService
            .CarregarAsync(idTransacao, idDespesa, mes, ano, cancellationToken)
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
        (Transacao transacao,
            DespesaMes despesaMes,
            Maybe<Despesa> despesaQueUsaATransacao,
            PagamentosFaturas pagamentosFaturas,
            TransferenciasProprias transferenciasProprias,
            EmpresasUsuario empresasUsuario,
            CartoesUsuario cartoesUsuario) = agregados;
        Despesa despesa = despesaMes.Despesa;

        // O Value é seguro: a FK garante o beneficiário da despesa, ou o da recorrente que a prevê, que é do mesmo usuário.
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
                pagamentosFaturas,
                transferenciasProprias,
                empresasUsuario,
                cartoesUsuario,
                registro)
            .MapError(ErrosParaModelo.De)
            .Tap(() => _conciliacaoEstornosAppService.ConciliarAposVinculoAsync(transacao, agregados.DespesasNovas, cancellationToken))
            .Tap(() => _despesasMesAppService.AdicionarProjetadaAsync(despesaMes, cancellationToken))
            .Map(() => VinculoParaModelo.De(transacao, despesa, pagamentosFaturas, refazVinculoDesfeito: false));
    }
}
