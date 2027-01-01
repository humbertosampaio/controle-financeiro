using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Cartoes;
using CSharpFunctionalExtensions;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Cartoes.AlterarCicloFatura;

/// <summary>
/// Troca os dias de vencimento e de fechamento de um cartão do usuário e dos outros finais da mesma fatura. As despesas
/// deles que nenhuma fatura importada trouxe passam a seguir os dias novos quando o worker trata o evento do ciclo.
/// </summary>
public sealed class AlterarCicloFaturaCartaoEndpoint : Endpoint<AlterarCicloFaturaCartaoRequest>
{
    private readonly ICartaoRepository _cartaoRepository;
    private readonly IUnitOfWork _unitOfWork;

    public AlterarCicloFaturaCartaoEndpoint(ICartaoRepository cartaoRepository, IUnitOfWork unitOfWork)
    {
        _cartaoRepository = cartaoRepository;
        _unitOfWork = unitOfWork;
    }

    public override void Configure()
    {
        Put("cartoes/{idCartao}/ciclo-fatura");
        Description(rota => rota.Produces(StatusCodes.Status404NotFound));
    }

    public override async Task HandleAsync(AlterarCicloFaturaCartaoRequest req, CancellationToken ct)
    {
        CartoesUsuario cartoesUsuario = await _cartaoRepository.ListarAsync(ct);
        Maybe<Cartao> cartao = cartoesUsuario.Obter(IdCartao.From(req.IdCartao));

        if (cartao.HasNoValue)
        {
            await Send.NotFoundAsync(ct);
            return;
        }

        cartoesUsuario.AlterarCicloFatura(cartao.Value, CicloFatura.Criar((DiaVencimentoCartao)req.DiaVencimento, (DiaFechamentoCartao)req.DiaFechamento));
        await _unitOfWork.CommitAsync(ct);

        await Send.NoContentAsync(ct);
    }
}
