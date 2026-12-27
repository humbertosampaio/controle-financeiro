using ControleFinanceiro.Domain.Empresas;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Empresas.Listar;

/// <summary>As empresas do usuário com o que o cadastro e a alteração recebem.</summary>
public sealed class ListarEmpresasEndpoint : Endpoint<ListarEmpresasRequest, ListarEmpresasResponse>
{
    private readonly IEmpresaRepository _empresaRepository;

    public ListarEmpresasEndpoint(IEmpresaRepository empresaRepository)
    {
        _empresaRepository = empresaRepository;
    }

    public override void Configure()
    {
        Get("usuarios/{idUsuario}/empresas");
        AllowAnonymous();
    }

    public override async Task HandleAsync(ListarEmpresasRequest req, CancellationToken ct)
    {
        EmpresasUsuario empresasUsuario = await _empresaRepository.ListarAsync(ct);

        ListarEmpresasResponse.Empresa[] empresasResponse = empresasUsuario
            .OrderBy(e => e.RazaoSocial.Value, StringComparer.CurrentCultureIgnoreCase)
            .Select(Ler)
            .ToArray();

        await Send.OkAsync(
            new ListarEmpresasResponse(empresasResponse),
            ct);
    }

    private static ListarEmpresasResponse.Empresa Ler(Empresa empresa)
    {
        return new(
            empresa.Id,
            empresa.Cnpj,
            empresa.RazaoSocial,
            empresa.Aliases.Select(a => a.TextoOriginal).ToArray());
    }
}
