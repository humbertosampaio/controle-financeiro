using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Services;
using CSharpFunctionalExtensions;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Usuarios.AlterarPapelCartao;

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
        Put("usuarios/{idUsuario}/cartoes/{idCartao}/papel");
        AllowAnonymous();
    }

    public override async Task HandleAsync(AlterarPapelCartaoRequest req, CancellationToken ct)
    {
        IReadOnlyList<Cartao> cartoesDoUsuario = await _cartaoRepository.ListarAsync(ct);
        IdCartao idCartao = IdCartao.From(req.IdCartao);
        Maybe<Cartao> cartao = cartoesDoUsuario.TryFirst(c => c.Id == idCartao);

        if (cartao.HasNoValue)
        {
            await Send.NotFoundAsync(ct);
            return;
        }

        CartaoFactory.AlterarPapel(cartoesDoUsuario, cartao.Value, PapelCartao.FromValue(req.Papel));
        await _unitOfWork.CommitAsync(ct);

        await Send.NoContentAsync(ct);
    }
}
