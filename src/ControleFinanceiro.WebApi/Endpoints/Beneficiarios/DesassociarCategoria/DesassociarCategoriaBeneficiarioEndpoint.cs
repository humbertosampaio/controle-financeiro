using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Beneficiarios;
using CSharpFunctionalExtensions;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Beneficiarios.DesassociarCategoria;

/// <summary>
/// Desassocia a categoria do beneficiário. As despesas dele sem categoria própria deixam de mostrá-la, inclusive as já
/// gravadas. A categoria continua existindo. O beneficiário sem categoria responde 204 sem mudar nada.
/// </summary>
public sealed class DesassociarCategoriaBeneficiarioEndpoint : Endpoint<DesassociarCategoriaBeneficiarioRequest>
{
    private readonly IBeneficiarioRepository _beneficiarioRepository;
    private readonly IUnitOfWork _unitOfWork;

    public DesassociarCategoriaBeneficiarioEndpoint(IBeneficiarioRepository beneficiarioRepository, IUnitOfWork unitOfWork)
    {
        _beneficiarioRepository = beneficiarioRepository;
        _unitOfWork = unitOfWork;
    }

    public override void Configure()
    {
        Delete("beneficiarios/{idBeneficiario}/associacao-categoria");
        Description(rota => rota.Produces(StatusCodes.Status404NotFound));
    }

    public override async Task HandleAsync(DesassociarCategoriaBeneficiarioRequest req, CancellationToken ct)
    {
        Maybe<Beneficiario> beneficiario = await _beneficiarioRepository.ObterAsync(IdBeneficiario.From(req.IdBeneficiario), ct);
        if (beneficiario.HasNoValue)
        {
            await Send.NotFoundAsync(ct);
            return;
        }

        beneficiario.Value.DesassociarCategoria();
        await _unitOfWork.CommitAsync(ct);

        await Send.NoContentAsync(ct);
    }
}
