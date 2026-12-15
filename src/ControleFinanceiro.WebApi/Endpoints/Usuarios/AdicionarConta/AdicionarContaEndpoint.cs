using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using CSharpFunctionalExtensions;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Usuarios.AdicionarConta;

public sealed class AdicionarContaEndpoint : Endpoint<AdicionarContaRequest, AdicionarContaResponse, AdicionarContaMapper>
{
    private readonly IUsuarioAtual _usuarioAtual;
    private readonly IContaRepository _contaRepository;
    private readonly IUnitOfWork _unitOfWork;

    public AdicionarContaEndpoint(
        IUsuarioAtual usuarioAtual,
        IContaRepository contaRepository,
        IUnitOfWork unitOfWork)
    {
        _usuarioAtual = usuarioAtual;
        _contaRepository = contaRepository;
        _unitOfWork = unitOfWork;
    }

    public override void Configure()
    {
        Post("usuarios/{idUsuario}/contas");
        AllowAnonymous();
    }

    public override async Task HandleAsync(AdicionarContaRequest req, CancellationToken ct)
    {
        IdUsuario idUsuario = _usuarioAtual.Id;

        IReadOnlyList<ContaBancaria> contasDoUsuario = await _contaRepository.ListarAsync(ct);

        Result<ContaBancaria, Erro> criada = ContaBancariaFactory.Criar(
            idUsuario,
            contasDoUsuario,
            Banco.FromValue(req.Banco),
            TipoConta.FromValue(req.Tipo),
            (SufixoConta)req.Sufixo);

        if (!criada.TryGetValue(out ContaBancaria? conta, out Erro? erro))
        {
            await EnviarErroAsync(erro, ct);
            return;
        }

        await _contaRepository.AdicionarAsync(conta, ct);
        await _unitOfWork.CommitAsync(ct);

        await SendMapped(conta, StatusCodes.Status201Created, ct);
    }

    private async Task EnviarErroAsync(Erro erro, CancellationToken ct)
    {
        switch (erro)
        {
            case ErroContaJaCadastrada:
                AddError(r => r.Sufixo, erro.Descricao);
                await Send.ErrorsAsync(StatusCodes.Status409Conflict, ct);
                break;

            // A mensagem leva só o código, e não a descrição, que cita o banco e o final da conta.
            default:
                throw new InvalidOperationException($"Erro sem status mapeado: {erro.Codigo}");
        }
    }
}
