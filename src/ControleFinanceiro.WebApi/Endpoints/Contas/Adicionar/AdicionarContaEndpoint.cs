using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using CSharpFunctionalExtensions;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Contas.Adicionar;

/// <summary>Cadastra uma conta bancária do usuário. O final que ele já tem no mesmo banco responde 409.</summary>
public sealed class AdicionarContaEndpoint : Endpoint<AdicionarContaRequest, AdicionarContaResponse, AdicionarContaMapper>
{
    private readonly IContaRepository _contaRepository;
    private readonly IUnitOfWork _unitOfWork;

    public AdicionarContaEndpoint(
        IContaRepository contaRepository,
        IUnitOfWork unitOfWork)
    {
        _contaRepository = contaRepository;
        _unitOfWork = unitOfWork;
    }

    public override void Configure()
    {
        Post("contas");
        Description(rota => rota
            .Produces<AdicionarContaResponse>(StatusCodes.Status201Created)
            .ProducesProblemDetails(StatusCodes.Status409Conflict));
    }

    public override async Task HandleAsync(AdicionarContaRequest req, CancellationToken ct)
    {
        ContasUsuario contasDoUsuario = await _contaRepository.ListarAsync(ct);

        Result<ContaBancaria, Erro> criada = contasDoUsuario.Criar(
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

            default:
                throw erro.CriarExcecaoStatusNaoMapeado();
        }

        Logger.RegistrarErro(erro);
    }
}
