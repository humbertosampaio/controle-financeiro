using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using CSharpFunctionalExtensions;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas.ConfirmarLigacaoRecorrente;

/// <summary>
/// Liga a uma despesa recorrente a compra que a fatura trouxe e que o usuário confirma ser dela: a compra passa a ser a despesa da
/// recorrente no mês, no lugar da prevista. Vale para a que a ligação automática deixou em dúvida, inclusive fora da margem de
/// valor, e para a que teve a ligação desfeita.
/// A despesa que já tem recorrente, também ao repetir a chamada, a compra anterior ao início da recorrente e o mês em que ela já
/// tem despesa gravada respondem 409. A despesa que não é uma compra da recorrente responde 422. A despesa ou a recorrente que não
/// existe responde 404, inclusive a despesa só prevista, que ainda não está gravada.
/// Use depois de o worker tratar a importação: antes, a compra devolvida ainda pode ser confirmada, porque o estorno dela não foi
/// registrado.
/// </summary>
public sealed class ConfirmarLigacaoRecorrenteEndpoint : Endpoint<ConfirmarLigacaoRecorrenteRequest>
{
    private readonly IDespesaRepository _despesaRepository;
    private readonly IDespesaRecorrenteRepository _despesaRecorrenteRepository;
    private readonly ICartaoRepository _cartaoRepository;
    private readonly IUnitOfWork _unitOfWork;

    public ConfirmarLigacaoRecorrenteEndpoint(
        IDespesaRepository despesaRepository,
        IDespesaRecorrenteRepository despesaRecorrenteRepository,
        ICartaoRepository cartaoRepository,
        IUnitOfWork unitOfWork)
    {
        _despesaRepository = despesaRepository;
        _despesaRecorrenteRepository = despesaRecorrenteRepository;
        _cartaoRepository = cartaoRepository;
        _unitOfWork = unitOfWork;
    }

    public override void Configure()
    {
        Post("despesas/{idDespesa}/recorrente");
        Description(rota => rota
            .Produces(StatusCodes.Status404NotFound)
            .ProducesProblemDetails(StatusCodes.Status409Conflict)
            .ProducesProblemDetails(StatusCodes.Status422UnprocessableEntity));
    }

    public override async Task HandleAsync(ConfirmarLigacaoRecorrenteRequest req, CancellationToken ct)
    {
        Maybe<Despesa> despesa = await _despesaRepository.ObterAsync(IdDespesa.From(req.IdDespesa), ct);
        Maybe<DespesaRecorrente> recorrente = await _despesaRecorrenteRepository.ObterAsync(IdDespesaRecorrente.From(req.IdDespesaRecorrente), ct);
        if (despesa.HasNoValue || recorrente.HasNoValue)
        {
            await Send.NotFoundAsync(ct);
            return;
        }

        CartoesUsuario cartoesUsuario = await _cartaoRepository.ListarAsync(ct);
        IReadOnlyList<DespesaInteira> despesasGravadas = await _despesaRepository.ListarDaRecorrenteAsync(recorrente.Value.Id, ct);

        UnitResult<Erro> ligacao = ConfirmacaoLigacaoRecorrenteService.Confirmar(
            despesa.Value,
            recorrente.Value,
            cartoesUsuario,
            despesasGravadas);
        if (ligacao.IsFailure)
        {
            await EnviarErroAsync(ligacao.Error, ct);
            return;
        }

        await _unitOfWork.CommitAsync(ct);
        await Send.NoContentAsync(ct);
    }

    private async Task EnviarErroAsync(Erro erro, CancellationToken ct)
    {
        AddError(r => r.IdDespesaRecorrente, erro.Descricao);

        switch (erro)
        {
            case ErroDespesaJaTemRecorrente or ErroRecorrenteJaTemDespesaMes or ErroCompraAnteriorInicioRecorrente:
                await Send.ErrorsAsync(StatusCodes.Status409Conflict, ct);
                break;

            case ErroCompraIncompativelComRecorrente:
                await Send.ErrorsAsync(StatusCodes.Status422UnprocessableEntity, ct);
                break;

            default:
                throw erro.CriarExcecaoStatusNaoMapeado();
        }

        Logger.RegistrarErro(erro);
    }
}
