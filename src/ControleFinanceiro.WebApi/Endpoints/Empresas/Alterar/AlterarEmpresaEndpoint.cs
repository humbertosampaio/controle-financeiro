using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using CSharpFunctionalExtensions;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Empresas.Alterar;

/// <summary>
/// Substitui o CNPJ, a razão social e os aliases da empresa. O reconhecimento é calculado na leitura, então a mudança vale
/// na hora para as transações já importadas.
/// </summary>
public sealed class AlterarEmpresaEndpoint : Endpoint<AlterarEmpresaRequest>
{
    private readonly IUsuarioRepository _usuarioRepository;
    private readonly IEmpresaRepository _empresaRepository;
    private readonly IUnitOfWork _unitOfWork;

    public AlterarEmpresaEndpoint(
        IUsuarioRepository usuarioRepository,
        IEmpresaRepository empresaRepository,
        IUnitOfWork unitOfWork)
    {
        _usuarioRepository = usuarioRepository;
        _empresaRepository = empresaRepository;
        _unitOfWork = unitOfWork;
    }

    public override void Configure()
    {
        Put("usuarios/{idUsuario}/empresas/{idEmpresa}");
        AllowAnonymous();
    }

    public override async Task HandleAsync(AlterarEmpresaRequest req, CancellationToken ct)
    {
        EmpresasUsuario empresasUsuario = await _empresaRepository.ListarAsync(ct);
        Maybe<Empresa> empresa = empresasUsuario.Obter(IdEmpresa.From(req.IdEmpresa));
        if (empresa.HasNoValue)
        {
            await Send.NotFoundAsync(ct);
            return;
        }

        // O UsuarioRotaPreProcessor já respondeu 404 quando o usuário não existe.
        Maybe<Usuario> usuario = await _usuarioRepository.ObterPorIdAsync(IdUsuario.From(req.IdUsuario), ct);

        UnitResult<Erro> alterada = EmpresaFactory.Alterar(
            usuario.Value,
            empresasUsuario,
            empresa.Value,
            (Cnpj)req.Cnpj,
            (TextoObrigatorio)req.RazaoSocial,
            req.Aliases.Select(alias => (AliasEmpresa)alias).ToArray());

        if (alterada.IsFailure)
        {
            await EnviarErroAsync(alterada.Error, ct);
            return;
        }

        await _unitOfWork.CommitAsync(ct);

        await Send.NoContentAsync(ct);
    }

    private async Task EnviarErroAsync(Erro erro, CancellationToken ct)
    {
        switch (erro)
        {
            case ErroEmpresaJaCadastrada:
                AddError(r => r.Cnpj, erro.Descricao);
                await Send.ErrorsAsync(StatusCodes.Status409Conflict, ct);
                break;

            case ErroAliasEmpresaJaAtribuido:
                AddError(r => r.Aliases, erro.Descricao);
                await Send.ErrorsAsync(StatusCodes.Status409Conflict, ct);
                break;

            case ErroAliasNaoIdentificaEmpresa:
                AddError(r => r.Aliases, erro.Descricao);
                await Send.ErrorsAsync(StatusCodes.Status422UnprocessableEntity, ct);
                break;

            default:
                throw erro.CriarExcecaoStatusNaoMapeado();
        }

        Logger.RegistrarErro(erro);
    }
}
