using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Cartoes;
using CSharpFunctionalExtensions;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Cartoes.AlterarPapel;

/// <summary>
/// Troca o papel de um cartão do usuário, que a importação passa a não trocar. O cartão que vira principal substitui o
/// principal vigente do mesmo banco.
/// </summary>
public sealed class AlterarPapelCartaoEndpoint : Endpoint<AlterarPapelCartaoRequest>
{
    private readonly ICartaoRepository _cartaoRepository;
    private readonly IUnitOfWork _unitOfWork;

    public AlterarPapelCartaoEndpoint(ICartaoRepository cartaoRepository, IUnitOfWork unitOfWork)
    {
        _cartaoRepository = cartaoRepository;
        _unitOfWork = unitOfWork;
    }

    public override void Configure()
    {
        Put("cartoes/{idCartao}/papel");
        Description(rota => rota.Produces(StatusCodes.Status404NotFound));
    }

    public override async Task HandleAsync(AlterarPapelCartaoRequest req, CancellationToken ct)
    {
        CartoesUsuario cartoesDoUsuario = await _cartaoRepository.ListarAsync(ct);
        Maybe<Cartao> cartao = cartoesDoUsuario.Obter(IdCartao.From(req.IdCartao));

        if (cartao.HasNoValue)
        {
            await Send.NotFoundAsync(ct);
            return;
        }

        cartoesDoUsuario.AlterarPapel(cartao.Value, PapelCartao.FromValue(req.Papel));
        await _unitOfWork.CommitAsync(ct);

        await Send.NoContentAsync(ct);
    }
}
