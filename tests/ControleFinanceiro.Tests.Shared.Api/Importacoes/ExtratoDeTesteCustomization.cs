using AutoFixture.Kernel;
using ControleFinanceiro.Domain.Contas;
using System.Reflection;

namespace ControleFinanceiro.Tests.Shared.Api.Importacoes;

/// <summary>
/// O tipo da conta do <see cref="ExtratoDeTeste"/> é um dos que a Pluggy informa, corrente ou poupança: o extrato é
/// importado dela. O <see cref="TipoConta"/> pedido fora dele é qualquer um.
/// </summary>
public sealed class ExtratoDeTesteCustomization : ICustomization
{
    public void Customize(IFixture fixture) => fixture.Customizations.Add(new TipoContaExtratoGenerator());

    private sealed class TipoContaExtratoGenerator : ISpecimenBuilder
    {
        private static readonly TipoConta[] _tiposPluggy = [TipoConta.ContaCorrente, TipoConta.ContaPoupanca];

        public object Create(object request, ISpecimenContext context)
        {
            if (request is not ParameterInfo parametro
                || parametro.ParameterType != typeof(TipoConta)
                || parametro.Member.DeclaringType != typeof(ExtratoDeTeste))
                return new NoSpecimen();

            return _tiposPluggy[Random.Shared.Next(_tiposPluggy.Length)];
        }
    }
}
