using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;

/// <summary>
/// Tudo sai do mesmo usuário e na mesma data, para a fatura e a despesa do cartão caírem no mesmo mês. O nome tem duas
/// palavras, o mínimo para ser reconhecido, e nenhum texto gerado o traz.
/// </summary>
public class TransferenciaAutoDataAttribute : DomainAutoDataAttribute
{
    public TransferenciaAutoDataAttribute()
        : this(_ => { })
    {
    }

    /// <param name="config">O cenário da classe de teste, aplicado depois de fixar o usuário e a data.</param>
    protected TransferenciaAutoDataAttribute(Action<IFixture> config)
        : base(fixture =>
        {
            Usuario usuario = Usuario.Criar((TextoObrigatorio)"Fulano Fictício", fixture.Create<ReaisNaoNegativo>(), descontosSalariais: []);
            fixture.Inject(usuario);
            fixture.Inject(usuario.Id);
            fixture.Freeze<DateOnly>();
            config(fixture);
        })
    {
    }
}
