using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Cartoes.Eventos;

/// <summary>
/// O usuário corrigiu o ciclo da fatura do <see cref="Cartao"/>, registrado por ele no
/// <see cref="Cartao.AlterarCicloFatura"/> quando os dias mudam. As despesas do cartão que nenhuma fatura importada trouxe
/// foram projetadas com o ciclo anterior. O evento leva só os ids: quem o trata lê o ciclo atual.
/// </summary>
[DomainEventName("ciclo-fatura-cartao-alterado")]
public sealed record class CicloFaturaCartaoAlteradoEvent(IdUsuario IdUsuario, IdCartao IdCartao) : IDomainEvent, IPertenceAoUsuario;
