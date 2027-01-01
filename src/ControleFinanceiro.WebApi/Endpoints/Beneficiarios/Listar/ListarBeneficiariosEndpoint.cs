using ControleFinanceiro.Domain.Beneficiarios;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Beneficiarios.Listar;

/// <summary>Os beneficiários do usuário com a categoria e os aliases de cada um, para a tela da resolução e a do cadastro.</summary>
public sealed class ListarBeneficiariosEndpoint : EndpointWithoutRequest<ListarBeneficiariosResponse>
{
    private readonly IBeneficiarioRepository _beneficiarioRepository;

    public ListarBeneficiariosEndpoint(IBeneficiarioRepository beneficiarioRepository)
    {
        _beneficiarioRepository = beneficiarioRepository;
    }

    public override void Configure()
    {
        Get("beneficiarios");
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        BeneficiariosUsuario beneficiarios = await _beneficiarioRepository.ListarAsync(ct);

        ListarBeneficiariosResponse.Beneficiario[] beneficiariosResponse = beneficiarios
            .OrderBy(b => b.Nome.Value, StringComparer.CurrentCultureIgnoreCase)
            .Select(Ler)
            .ToArray();

        await Send.OkAsync(
            new ListarBeneficiariosResponse(beneficiariosResponse),
            ct);
    }

    private static ListarBeneficiariosResponse.Beneficiario Ler(Beneficiario beneficiario)
    {
        return new(
            beneficiario.Id,
            beneficiario.Nome,
            beneficiario.IdCategoria,
            beneficiario.Aliases.Select(a => a.Alias.TextoOriginal).ToArray());
    }
}
