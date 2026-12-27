using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using CSharpFunctionalExtensions;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Empresas.Cadastrar;

/// <summary>Cadastra uma empresa do usuário, reconhecida nas transações da conta pelo CNPJ e pelos aliases.</summary>
public sealed class CadastrarEmpresaEndpoint : Endpoint<CadastrarEmpresaRequest, CadastrarEmpresaResponse>
{
    private readonly IUsuarioRepository _usuarioRepository;
    private readonly IEmpresaRepository _empresaRepository;
    private readonly IUnitOfWork _unitOfWork;

    public CadastrarEmpresaEndpoint(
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
        Post("usuarios/{idUsuario}/empresas");
        AllowAnonymous();
    }

    public override async Task HandleAsync(CadastrarEmpresaRequest req, CancellationToken ct)
    {
        // O UsuarioRotaPreProcessor já respondeu 404 quando o usuário não existe.
        Maybe<Usuario> usuario = await _usuarioRepository.ObterPorIdAsync(IdUsuario.From(req.IdUsuario), ct);
        EmpresasUsuario empresasUsuario = await _empresaRepository.ListarAsync(ct);

        Result<Empresa, Erro> cadastrada = EmpresaFactory.Criar(
            usuario.Value,
            empresasUsuario,
            (Cnpj)req.Cnpj,
            (TextoObrigatorio)req.RazaoSocial,
            req.Aliases.Select(alias => (AliasEmpresa)alias).ToArray());

        if (!cadastrada.TryGetValue(out Empresa? empresa, out Erro? erro))
        {
            await EnviarErroAsync(erro, ct);
            return;
        }

        await _empresaRepository.AdicionarAsync(empresa, ct);
        await _unitOfWork.CommitAsync(ct);

        await Send.ResponseAsync(new CadastrarEmpresaResponse(empresa.Id), StatusCodes.Status201Created, ct);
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
