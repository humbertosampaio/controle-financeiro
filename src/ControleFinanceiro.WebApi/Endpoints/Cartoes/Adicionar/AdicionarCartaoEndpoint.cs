using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using CSharpFunctionalExtensions;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Cartoes.Adicionar;

/// <summary>
/// Cadastra um cartão do usuário. O final que ele já tem no mesmo banco responde 409. O cartão cadastrado como principal
/// substitui o principal vigente do banco.
/// </summary>
public sealed class AdicionarCartaoEndpoint : Endpoint<AdicionarCartaoRequest, AdicionarCartaoResponse, AdicionarCartaoMapper>
{
    private readonly ICartaoRepository _cartaoRepository;
    private readonly IUnitOfWork _unitOfWork;

    public AdicionarCartaoEndpoint(
        ICartaoRepository cartaoRepository,
        IUnitOfWork unitOfWork)
    {
        _cartaoRepository = cartaoRepository;
        _unitOfWork = unitOfWork;
    }

    public override void Configure()
    {
        Post("cartoes");
        Description(rota => rota
            .Produces<AdicionarCartaoResponse>(StatusCodes.Status201Created)
            .ProducesProblemDetails(StatusCodes.Status409Conflict));
    }

    public override async Task HandleAsync(AdicionarCartaoRequest req, CancellationToken ct)
    {
        CartoesUsuario cartoesDoUsuario = await _cartaoRepository.ListarAsync(ct);

        Result<Cartao, Erro> criado = cartoesDoUsuario.Criar(
            Banco.FromValue(req.Banco),
            (SufixoCartao)req.Sufixo,
            CicloFatura.Criar((DiaVencimentoCartao)req.DiaVencimento, (DiaFechamentoCartao)req.DiaFechamento),
            PapelCartao.FromValue(req.Papel));

        if (!criado.TryGetValue(out Cartao? cartao, out Erro? erro))
        {
            await EnviarErroAsync(erro, ct);
            return;
        }

        await _cartaoRepository.AdicionarAsync(cartao, ct);
        await _unitOfWork.CommitAsync(ct);

        await SendMapped(cartao, StatusCodes.Status201Created, ct);
    }

    private async Task EnviarErroAsync(Erro erro, CancellationToken ct)
    {
        switch (erro)
        {
            case ErroCartaoJaCadastrado:
                AddError(r => r.Sufixo, erro.Descricao);
                await Send.ErrorsAsync(StatusCodes.Status409Conflict, ct);
                break;

            default:
                throw erro.CriarExcecaoStatusNaoMapeado();
        }

        Logger.RegistrarErro(erro);
    }
}
