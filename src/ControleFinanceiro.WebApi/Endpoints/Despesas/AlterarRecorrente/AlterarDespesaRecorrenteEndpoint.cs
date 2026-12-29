using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using CSharpFunctionalExtensions;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas.AlterarRecorrente;

/// <summary>
/// Altera a margem de valor, o mês de início ou os dois numa despesa recorrente do usuário. O início posterior a uma
/// despesa já gravada responde 409, e nada muda.
/// </summary>
public sealed class AlterarDespesaRecorrenteEndpoint : Endpoint<AlterarDespesaRecorrenteRequest>
{
    private readonly IDespesaRecorrenteRepository _despesaRecorrenteRepository;
    private readonly IDespesaRepository _despesaRepository;
    private readonly IUnitOfWork _unitOfWork;

    public AlterarDespesaRecorrenteEndpoint(
        IDespesaRecorrenteRepository despesaRecorrenteRepository,
        IDespesaRepository despesaRepository,
        IUnitOfWork unitOfWork)
    {
        _despesaRecorrenteRepository = despesaRecorrenteRepository;
        _despesaRepository = despesaRepository;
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

        if (req.Inicio is InicioRecorrenteDto inicio)
        {
            UnitResult<Erro> alteracao = await AlterarInicioAsync(despesaRecorrente.Value, (MesInicioRecorrente)(inicio.Mes, inicio.Ano), ct);
            if (alteracao.IsFailure)
            {
                await EnviarErroAsync(alteracao.Error, ct);
                return;
            }
        }

        if (req.MargemValor is decimal margemValor)
            despesaRecorrente.Value.AlterarMargemValor((MargemValor)margemValor);

        await _unitOfWork.CommitAsync(ct);

        await Send.NoContentAsync(ct);
    }

    private async Task<UnitResult<Erro>> AlterarInicioAsync(
        DespesaRecorrente despesaRecorrente,
        MesInicioRecorrente mesInicio,
        CancellationToken ct)
    {
        IReadOnlyList<DespesaInteira> despesasGravadas = await _despesaRepository.ListarDaRecorrenteAsync(despesaRecorrente.Id, ct);

        return AlteracaoInicioRecorrenteService.Alterar(despesaRecorrente, despesasGravadas, mesInicio);
    }

    private async Task EnviarErroAsync(Erro erro, CancellationToken ct)
    {
        switch (erro)
        {
            case ErroInicioPosteriorDespesaGravada:
                AddError(r => r.Inicio!, erro.Descricao);
                await Send.ErrorsAsync(StatusCodes.Status409Conflict, ct);
                break;

            default:
                throw erro.CriarExcecaoStatusNaoMapeado();
        }

        Logger.RegistrarErro(erro);
    }
}
