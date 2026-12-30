using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Despesas.Eventos;

/// <summary>
/// O valor da <see cref="DespesaRecorrente"/> mudou, registrado por ela no <see cref="DespesaRecorrente.AlterarValor"/>.
/// Ele é a referência da margem: compras das faturas já importadas que não serviam a ela podem passar a servir.
/// </summary>
[DomainEventName("valor-recorrente-alterado")]
public sealed record class ValorRecorrenteAlteradoEvent(IdUsuario IdUsuario, IdDespesaRecorrente IdDespesaRecorrente)
    : IDomainEvent, IPertenceAoUsuario;
