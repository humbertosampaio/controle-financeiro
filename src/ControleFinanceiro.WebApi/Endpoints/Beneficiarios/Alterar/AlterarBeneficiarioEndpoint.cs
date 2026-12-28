using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using CSharpFunctionalExtensions;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Beneficiarios.Alterar;

/// <summary>
/// Altera um beneficiário do usuário. Hoje, só o nome pode mudar. Os aliases ficam, e o nome pode repetir o de outro
/// beneficiário: a busca casa só com os aliases.
/// </summary>
public sealed class AlterarBeneficiarioEndpoint : Endpoint<AlterarBeneficiarioRequest>
{
    private readonly IBeneficiarioRepository _beneficiarioRepository;
    private readonly IUnitOfWork _unitOfWork;

    public AlterarBeneficiarioEndpoint(IBeneficiarioRepository beneficiarioRepository, IUnitOfWork unitOfWork)
    {
        _beneficiarioRepository = beneficiarioRepository;
        _unitOfWork = unitOfWork;
    }

    public override void Configure()
    {
        Patch("usuarios/{idUsuario}/beneficiarios/{idBeneficiario}");
        AllowAnonymous();
    }

    public override async Task HandleAsync(AlterarBeneficiarioRequest req, CancellationToken ct)
    {
        Maybe<Beneficiario> beneficiario = await _beneficiarioRepository.ObterAsync(IdBeneficiario.From(req.IdBeneficiario), ct);
        if (beneficiario.HasNoValue)
        {
            await Send.NotFoundAsync(ct);
            return;
        }

        beneficiario.Value.Renomear((TextoObrigatorio)req.Nome);
        await _unitOfWork.CommitAsync(ct);

        await Send.NoContentAsync(ct);
    }
}
