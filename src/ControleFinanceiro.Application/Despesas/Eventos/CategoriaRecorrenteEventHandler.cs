using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Despesas.Eventos;
using ControleFinanceiro.Domain.Services;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;

namespace ControleFinanceiro.Application.Despesas.Eventos;

/// <summary>
/// Leva a categoria trocada na recorrente às despesas gravadas dela, pelo
/// <see cref="AlteracaoCategoriaRecorrenteService"/>. Lê a categoria atual da recorrente, então a repetição e a ordem dos
/// eventos não importam. Altera só despesas, e não faz nada quando a recorrente não existe mais. O log leva só a contagem.
/// </summary>
public sealed class CategoriaRecorrenteEventHandler : IEventHandler<CategoriaRecorrenteAlteradaEvent>
{
    private readonly IDespesaRecorrenteRepository _despesaRecorrenteRepository;
    private readonly IDespesaRepository _despesaRepository;
    private readonly ILogger<CategoriaRecorrenteEventHandler> _logger;

    public CategoriaRecorrenteEventHandler(
        IDespesaRecorrenteRepository despesaRecorrenteRepository,
        IDespesaRepository despesaRepository,
        ILogger<CategoriaRecorrenteEventHandler> logger)
    {
        _despesaRecorrenteRepository = despesaRecorrenteRepository;
        _despesaRepository = despesaRepository;
        _logger = logger;
    }

    public async Task HandleAsync(CategoriaRecorrenteAlteradaEvent evento, CancellationToken ct)
    {
        Maybe<DespesaRecorrente> recorrente = await _despesaRecorrenteRepository.ObterAsync(evento.IdDespesaRecorrente, ct);
        if (recorrente.HasNoValue)
            return;

        IReadOnlyList<DespesaInteira> despesasGravadas = await _despesaRepository.ListarDaRecorrenteAsync(evento.IdDespesaRecorrente, ct);

        AlteracaoCategoriaRecorrenteService.AplicarNasDespesas(recorrente.Value, despesasGravadas);

        _logger.LogInformation("Categoria da recorrente levada a {Despesas} despesas gravadas dela.", despesasGravadas.Count);
    }
}
