using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Despesas.Eventos;

/// <summary>
/// Uma <see cref="DespesaRecorrente"/> foi cadastrada, registrado por ela ao nascer. As compras das faturas já importadas
/// podem ser dela.
/// </summary>
[DomainEventName("despesa-recorrente-cadastrada")]
public sealed record class DespesaRecorrenteCadastradaEvent(IdUsuario IdUsuario, IdDespesaRecorrente IdDespesaRecorrente)
    : IDomainEvent, IPertenceAoUsuario;
