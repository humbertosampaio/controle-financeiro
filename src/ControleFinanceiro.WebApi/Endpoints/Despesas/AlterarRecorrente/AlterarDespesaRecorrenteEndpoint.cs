using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.WebApi.Endpoints.Categorias;
using CSharpFunctionalExtensions;
using FastEndpoints;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas.AlterarRecorrente;

/// <summary>
/// Altera o valor, a margem de valor, a categoria e o mês de início de uma despesa recorrente do usuário, juntos ou
/// sozinhos. A categoria que não é do usuário responde 422, e o início posterior a uma despesa já gravada, 409: nos dois
/// casos, nada muda. As despesas já gravadas mantêm o valor e recebem a categoria nova depois, pelo worker, que também liga
/// à recorrente as compras das faturas já importadas que passam a servir com o valor, a margem ou o início novo.
/// </summary>
public sealed class AlterarDespesaRecorrenteEndpoint : Endpoint<AlterarDespesaRecorrenteRequest>
{
    private readonly IDespesaRecorrenteRepository _despesaRecorrenteRepository;
    private readonly IDespesaRepository _despesaRepository;
    private readonly ICategoriaDespesaRepository _categoriaRepository;
    private readonly IUnitOfWork _unitOfWork;

    public AlterarDespesaRecorrenteEndpoint(
        IDespesaRecorrenteRepository despesaRecorrenteRepository,
        IDespesaRepository despesaRepository,
        ICategoriaDespesaRepository categoriaRepository,
        IUnitOfWork unitOfWork)
    {
        _despesaRecorrenteRepository = despesaRecorrenteRepository;
        _despesaRepository = despesaRepository;
        _categoriaRepository = categoriaRepository;
        _unitOfWork = unitOfWork;
    }

    public override void Configure()
    {
        Patch("despesas-recorrentes/{idDespesaRecorrente}");
        Description(rota => rota
            .Produces(StatusCodes.Status404NotFound)
            .ProducesProblemDetails(StatusCodes.Status409Conflict)
            .ProducesProblemDetails(StatusCodes.Status422UnprocessableEntity));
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

        Maybe<CategoriaDespesa> categoria = req.IdCategoria is Guid idCategoria
            ? await _categoriaRepository.ObterAsync(IdCategoriaDespesa.From(idCategoria), ct)
            : Maybe<CategoriaDespesa>.None;
        if (req.IdCategoria is not null && categoria.HasNoValue)
        {
            AddError(r => r.IdCategoria, MensagensCategoria.CategoriaNaoEncontrada);
            await Send.ErrorsAsync(StatusCodes.Status422UnprocessableEntity, ct);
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

        if (req.Valor is decimal valor)
            despesaRecorrente.Value.AlterarValor((ReaisPositivo)valor);

        if (req.MargemValor is decimal margemValor)
            despesaRecorrente.Value.AlterarMargemValor((MargemValor)margemValor);

        if (categoria.HasValue)
            AlteracaoCategoriaRecorrenteService.Alterar(despesaRecorrente.Value, categoria.Value);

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
