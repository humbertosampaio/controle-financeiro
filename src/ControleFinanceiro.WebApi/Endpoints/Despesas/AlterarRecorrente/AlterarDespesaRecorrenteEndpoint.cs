using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Despesas;
using CSharpFunctionalExtensions;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas.AlterarRecorrente;

/// <summary>Altera uma despesa recorrente do usuário. Hoje, só a margem de valor pode mudar.</summary>
public sealed class AlterarDespesaRecorrenteEndpoint : Endpoint<AlterarDespesaRecorrenteRequest>
{
    private readonly IDespesaRecorrenteRepository _despesaRecorrenteRepository;
    private readonly IUnitOfWork _unitOfWork;

    public AlterarDespesaRecorrenteEndpoint(
        IDespesaRecorrenteRepository despesaRecorrenteRepository,
        IUnitOfWork unitOfWork)
    {
        _despesaRecorrenteRepository = despesaRecorrenteRepository;
        _unitOfWork = unitOfWork;
    }

    public override void Configure()
    {
        Patch("usuarios/{idUsuario}/despesas-recorrentes/{idDespesaRecorrente}");
        AllowAnonymous();
    }

    public override async Task HandleAsync(AlterarDespesaRecorrenteRequest req, CancellationToken ct)
    {
        Maybe<DespesaRecorrente> despesaRecorrente = await _despesaRecorrenteRepository.ObterAsync(
            IdDespesaRecorrente.From(req.IdDespesaRecorrente),
            ct);
        if (despesaRecorrente.HasNoValue)
        {
            await Send.NotFoundAsync(ct);
            return;
        }

        despesaRecorrente.Value.AlterarMargemValor((MargemValor)req.MargemValor!.Value);
        await _unitOfWork.CommitAsync(ct);

        await Send.NoContentAsync(ct);
    }
}
