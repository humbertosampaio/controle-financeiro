using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Importacoes.Eventos;

/// <summary>O extrato de uma conta foi importado, registrado pela <see cref="ImportacaoExtrato"/> que nasceu dele.</summary>
[DomainEventName("extrato-conta-importado")]
public sealed record ExtratoContaImportadoEvent(IdUsuario IdUsuario, IdImportacao IdImportacao, IdConta IdConta)
    : IDomainEvent, IPertenceAoUsuario;
