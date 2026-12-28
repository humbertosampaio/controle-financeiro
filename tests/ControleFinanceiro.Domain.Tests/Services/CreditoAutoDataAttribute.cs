using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;

namespace ControleFinanceiro.Domain.Tests.Services;

/// <summary>Tudo sai do mesmo usuário, do mesmo cartão e da mesma fatura, e as recorrentes são no crédito.</summary>
internal sealed class CreditoAutoDataAttribute : DomainAutoDataAttribute
{
    public CreditoAutoDataAttribute()
        : base(fixture =>
        {
            fixture.Freeze<IdUsuario>();
            fixture.Freeze<Cartao>();
            fixture.Freeze<VencimentoFatura>();
            fixture.Inject(FormaPagamento.Credito);
        })
    {
    }
}
