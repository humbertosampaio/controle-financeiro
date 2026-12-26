using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;

namespace ControleFinanceiro.Domain.Tests.Transferencias;

/// <summary>
/// Tudo sai do mesmo usuário e na mesma data, para a fatura e a despesa do cartão caírem no mesmo mês. O nome tem duas
/// palavras, o mínimo para ser reconhecido, e nenhum texto gerado o traz.
/// </summary>
public sealed class TransferenciaAutoDataAttribute : DomainAutoDataAttribute
{
    public TransferenciaAutoDataAttribute()
        : base(fixture =>
        {
            Usuario usuario = Usuario.Criar((TextoObrigatorio)"Fulano Fictício", fixture.Create<ReaisPositivo>(), descontosSalariais: []);
            fixture.Inject(usuario);
            fixture.Inject(usuario.Id);
            fixture.Freeze<DateOnly>();
        })
    {
    }
}
