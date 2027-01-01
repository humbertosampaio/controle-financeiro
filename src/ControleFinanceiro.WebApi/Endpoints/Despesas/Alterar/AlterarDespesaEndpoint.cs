using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using CSharpFunctionalExtensions;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas.Alterar;

/// <summary>
/// Altera uma despesa do usuário, de qualquer tipo. Hoje, só a categoria pode mudar. Não deixa a despesa sem categoria:
/// para deixar uma categoria de lado, usa-se a Outros. A despesa com recorrente responde 409: a categoria dela se troca na
/// recorrente.
/// </summary>
public sealed class AlterarDespesaEndpoint : Endpoint<AlterarDespesaRequest>
{
    private readonly IDespesaRepository _despesaRepository;
    private readonly ICategoriaDespesaRepository _categoriaRepository;
    private readonly IUnitOfWork _unitOfWork;

    public AlterarDespesaEndpoint(
        IDespesaRepository despesaRepository,
        ICategoriaDespesaRepository categoriaRepository,
        IUnitOfWork unitOfWork)
    {
        _despesaRepository = despesaRepository;
        _categoriaRepository = categoriaRepository;
        _unitOfWork = unitOfWork;
    }

    public override void Configure()
    {
        Patch("despesas/{idDespesa}");
        Description(rota => rota
            .Produces(StatusCodes.Status404NotFound)
            .ProducesProblemDetails(StatusCodes.Status409Conflict));
    }

    public override async Task HandleAsync(AlterarDespesaRequest req, CancellationToken ct)
    {
        Maybe<Despesa> despesa = await _despesaRepository.ObterAsync(IdDespesa.From(req.IdDespesa), ct);
        Maybe<CategoriaDespesa> categoria = await _categoriaRepository.ObterAsync(IdCategoriaDespesa.From(req.IdCategoria), ct);
        if (despesa.HasNoValue || categoria.HasNoValue)
        {
            await Send.NotFoundAsync(ct);
            return;
        }

        UnitResult<Erro> alteracao = AlteracaoCategoriaDespesaService.Alterar(despesa.Value, categoria.Value);
        if (alteracao.IsFailure)
        {
            await EnviarErroAsync(alteracao.Error, ct);
            return;
        }

        await _unitOfWork.CommitAsync(ct);
        await Send.NoContentAsync(ct);
    }

    private async Task EnviarErroAsync(Erro erro, CancellationToken ct)
    {
        switch (erro)
        {
            case ErroCategoriaDefinidaRecorrente:
                AddError(r => r.IdCategoria, erro.Descricao);
                await Send.ErrorsAsync(StatusCodes.Status409Conflict, ct);
                break;

            default:
                throw erro.CriarExcecaoStatusNaoMapeado();
        }

        Logger.RegistrarErro(erro);
    }
}
