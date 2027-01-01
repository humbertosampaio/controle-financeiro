using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.WebApi.Endpoints.Categorias;
using CSharpFunctionalExtensions;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Beneficiarios.Alterar;

/// <summary>
/// Altera o nome e a categoria de um beneficiário do usuário, juntos ou sozinhos. O campo ausente ou nulo não altera nada:
/// para desassociar a categoria, use o DELETE da associação. A categoria nova passa a valer para as despesas dele sem categoria
/// própria, inclusive as já gravadas. A que não é do usuário responde 422, e nada muda. Os aliases ficam, e o nome pode repetir
/// o de outro beneficiário: a busca casa só com eles.
/// </summary>
public sealed class AlterarBeneficiarioEndpoint : Endpoint<AlterarBeneficiarioRequest>
{
    private readonly IBeneficiarioRepository _beneficiarioRepository;
    private readonly ICategoriaDespesaRepository _categoriaRepository;
    private readonly IUnitOfWork _unitOfWork;

    public AlterarBeneficiarioEndpoint(
        IBeneficiarioRepository beneficiarioRepository,
        ICategoriaDespesaRepository categoriaRepository,
        IUnitOfWork unitOfWork)
    {
        _beneficiarioRepository = beneficiarioRepository;
        _categoriaRepository = categoriaRepository;
        _unitOfWork = unitOfWork;
    }

    public override void Configure()
    {
        Patch("beneficiarios/{idBeneficiario}");
        Description(rota => rota
            .Produces(StatusCodes.Status404NotFound)
            .ProducesProblemDetails(StatusCodes.Status422UnprocessableEntity));
    }

    public override async Task HandleAsync(AlterarBeneficiarioRequest req, CancellationToken ct)
    {
        Maybe<Beneficiario> beneficiario = await _beneficiarioRepository.ObterAsync(IdBeneficiario.From(req.IdBeneficiario), ct);
        if (beneficiario.HasNoValue)
        {
            await Send.NotFoundAsync(ct);
            return;
        }

        Maybe<CategoriaDespesa> categoria = req.IdCategoria is Guid idCategoria
            ? await _categoriaRepository.ObterAsync(IdCategoriaDespesa.From(idCategoria), ct)
            : Maybe<CategoriaDespesa>.None;
        if (req.IdCategoria is not null && categoria.HasNoValue)
        {
            AddError(r => r.IdCategoria, MensagensCategoria.CategoriaNaoEncontrada);
            await Send.ErrorsAsync(StatusCodes.Status422UnprocessableEntity, ct);
            return;
        }

        if (req.Nome is string nome)
            beneficiario.Value.Renomear((TextoObrigatorio)nome);

        if (categoria.HasValue)
            AlteracaoCategoriaBeneficiarioService.Alterar(beneficiario.Value, categoria.Value);

        await _unitOfWork.CommitAsync(ct);

        await Send.NoContentAsync(ct);
    }
}
