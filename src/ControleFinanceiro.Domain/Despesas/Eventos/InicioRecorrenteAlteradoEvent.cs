using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Despesas.Eventos;

/// <summary>
/// O mês de início da <see cref="DespesaRecorrente"/> mudou, registrado por ela no
/// <see cref="DespesaRecorrente.AlterarMesInicio"/>. Compras das faturas já importadas que não serviam a ela podem passar a servir.
/// </summary>
[DomainEventName("inicio-recorrente-alterado")]
public sealed record class InicioRecorrenteAlteradoEvent(IdUsuario IdUsuario, IdDespesaRecorrente IdDespesaRecorrente)
    : IDomainEvent, IPertenceAoUsuario;
