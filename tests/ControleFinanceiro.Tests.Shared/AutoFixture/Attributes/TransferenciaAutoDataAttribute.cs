using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;

/// <summary>Tudo sai do mesmo usuário e na mesma data, para a fatura e a despesa do cartão caírem no mesmo mês.</summary>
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
            fixture.Inject(fixture.Freeze<Usuario>().Id);
            fixture.Freeze<DateOnly>();
            config(fixture);
        })
    {
    }
}
