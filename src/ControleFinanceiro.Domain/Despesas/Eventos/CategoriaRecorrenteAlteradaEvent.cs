using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Despesas.Eventos;

/// <summary>
/// O usuário informou a categoria da <see cref="DespesaRecorrente"/>, registrado por ela no
/// <see cref="DespesaRecorrente.AlterarCategoria"/>, mesmo que a categoria seja a atual. As despesas já gravadas dela podem
/// ainda ter outra. O evento leva só os ids: quem o trata lê a categoria atual.
/// </summary>
[DomainEventName("categoria-recorrente-alterada")]
public sealed record class CategoriaRecorrenteAlteradaEvent(IdUsuario IdUsuario, IdDespesaRecorrente IdDespesaRecorrente)
    : IDomainEvent, IPertenceAoUsuario;
