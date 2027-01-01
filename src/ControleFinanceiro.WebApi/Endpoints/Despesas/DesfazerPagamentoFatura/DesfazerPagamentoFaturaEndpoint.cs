using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Transacoes;
using CSharpFunctionalExtensions;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas.DesfazerPagamentoFatura;

/// <summary>
/// Desfaz o pagamento da fatura pela saída da conta, apagando o registro dele. As despesas não mudam: as que a fatura cobrou
/// voltam a sair pendentes, com a cobrança. A saída sem pagamento de fatura, que não existe ou é de outro usuário não é
/// encontrada.
/// </summary>
public sealed class DesfazerPagamentoFaturaEndpoint : Endpoint<DesfazerPagamentoFaturaRequest>
{
    private readonly IPagamentoFaturaRepository _pagamentoFaturaRepository;
    private readonly IUnitOfWork _unitOfWork;

    public DesfazerPagamentoFaturaEndpoint(IPagamentoFaturaRepository pagamentoFaturaRepository, IUnitOfWork unitOfWork)
    {
        _pagamentoFaturaRepository = pagamentoFaturaRepository;
        _unitOfWork = unitOfWork;
    }

    public override void Configure()
    {
        Delete("despesas/pagamentos-fatura/{idTransacao}");
        Description(rota => rota.Produces(StatusCodes.Status404NotFound));
    }

    public override async Task HandleAsync(DesfazerPagamentoFaturaRequest req, CancellationToken ct)
    {
        PagamentosFaturas pagamentosFaturas = await _pagamentoFaturaRepository.ListarAsync(ct);
        Maybe<PagamentoFatura> pagamento = pagamentosFaturas.ObterDaSaida(IdTransacao.From(req.IdTransacao));
        if (pagamento.HasNoValue)
        {
            await Send.NotFoundAsync(ct);
            return;
        }

        _pagamentoFaturaRepository.Remover(pagamento.Value);
        await _unitOfWork.CommitAsync(ct);
        await Send.NoContentAsync(ct);
    }
}
