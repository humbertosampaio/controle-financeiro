using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Despesas.Eventos;

/// <summary>
/// A margem de valor da <see cref="DespesaRecorrente"/> mudou, registrado por ela no
/// <see cref="DespesaRecorrente.AlterarMargemValor"/>. Compras das faturas já importadas que não serviam a ela podem passar a servir.
/// </summary>
[DomainEventName("margem-recorrente-alterada")]
public sealed record class MargemRecorrenteAlteradaEvent(IdUsuario IdUsuario, IdDespesaRecorrente IdDespesaRecorrente)
    : IDomainEvent, IPertenceAoUsuario;
