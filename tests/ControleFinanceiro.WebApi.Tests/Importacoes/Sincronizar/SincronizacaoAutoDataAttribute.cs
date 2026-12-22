using AutoFixture.Kernel;
using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.WebApi.Tests.AutoFixture;

namespace ControleFinanceiro.WebApi.Tests.Importacoes.Sincronizar;

/// <summary>Só os tipos de conta que a Pluggy informa: corrente e poupança.</summary>
internal sealed class SincronizacaoAutoDataAttribute : AutoDataAttribute
{
    public SincronizacaoAutoDataAttribute()
        : base(() =>
        {
            ApiFixture fixture = ApiFixture.Create();
            fixture.Customizations.Insert(index: 0, new ElementsBuilder<TipoConta>(TipoConta.ContaCorrente, TipoConta.ContaPoupanca));
            return fixture;
        })
    {
    }
}
