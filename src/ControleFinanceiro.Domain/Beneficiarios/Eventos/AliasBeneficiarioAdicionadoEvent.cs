using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Beneficiarios.Eventos;

/// <summary>
/// Um texto passou a ser alias do <see cref="Beneficiario"/>, registrado por ele no
/// <see cref="Beneficiario.AdicionarAlias"/>. As compras do cartão com esse texto esperavam o alias para ganhar despesa.
/// </summary>
/// <param name="TextoAlias">
/// O <see cref="Shared.ValueObjects.Alias.TextoOriginal"/>: o alias vai como texto, porque o serializador do evento não
/// monta o value object.
/// </param>
[DomainEventName("alias-beneficiario-adicionado")]
public sealed record class AliasBeneficiarioAdicionadoEvent(IdUsuario IdUsuario, IdBeneficiario IdBeneficiario, string TextoAlias)
    : IDomainEvent, IPertenceAoUsuario;
