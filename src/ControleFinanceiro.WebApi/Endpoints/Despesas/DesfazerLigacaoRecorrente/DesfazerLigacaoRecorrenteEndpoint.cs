using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared;
using CSharpFunctionalExtensions;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas.DesfazerLigacaoRecorrente;

/// <summary>
/// Desfaz a ligação, automática ou confirmada pelo usuário, entre a compra que a fatura trouxe e uma despesa recorrente: a
/// despesa volta a não ser de nenhuma recorrente, com a cobrança e o pagamento como estão. Ela não é ligada de novo sozinha, e o
/// usuário ainda pode confirmá-la. A despesa que não foi ligada, como a que nasceu da recorrente, não tem o que desfazer (409).
/// </summary>
public sealed class DesfazerLigacaoRecorrenteEndpoint : Endpoint<DesfazerLigacaoRecorrenteRequest>
{
    private readonly IDespesaRepository _despesaRepository;
    private readonly IUnitOfWork _unitOfWork;

    public DesfazerLigacaoRecorrenteEndpoint(IDespesaRepository despesaRepository, IUnitOfWork unitOfWork)
    {
        _despesaRepository = despesaRepository;
        _unitOfWork = unitOfWork;
    }

    public override void Configure()
    {
        Delete("despesas/{idDespesa}/recorrente");
        Description(rota => rota
            .Produces(StatusCodes.Status404NotFound)
            .ProducesProblemDetails(StatusCodes.Status409Conflict));
    }

    public override async Task HandleAsync(DesfazerLigacaoRecorrenteRequest req, CancellationToken ct)
    {
        Maybe<Despesa> despesa = await _despesaRepository.ObterAsync(IdDespesa.From(req.IdDespesa), ct);
        if (despesa.HasNoValue)
        {
            await Send.NotFoundAsync(ct);
            return;
        }

        UnitResult<Erro> ligacaoDesfeita = despesa.Value is DespesaAdiada adiada
            ? adiada.DesfazerLigacaoRecorrente()
            : ErroDespesaNaoLigadaRecorrente.Instancia;
        if (ligacaoDesfeita.IsFailure)
        {
            await EnviarErroAsync(ligacaoDesfeita.Error, ct);
            return;
        }

        await _unitOfWork.CommitAsync(ct);
        await Send.NoContentAsync(ct);
    }

    private async Task EnviarErroAsync(Erro erro, CancellationToken ct)
    {
        switch (erro)
        {
            case ErroDespesaNaoLigadaRecorrente:
                AddError(erro.Descricao);
                await Send.ErrorsAsync(StatusCodes.Status409Conflict, ct);
                break;

            default:
                throw erro.CriarExcecaoStatusNaoMapeado();
        }

        Logger.RegistrarErro(erro);
    }
}
