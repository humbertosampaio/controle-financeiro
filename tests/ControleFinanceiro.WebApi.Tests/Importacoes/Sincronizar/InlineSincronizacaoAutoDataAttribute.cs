using AutoFixture.Xunit2;

namespace ControleFinanceiro.WebApi.Tests.Importacoes.Sincronizar;

/// <summary>Como o <see cref="SincronizacaoAutoDataAttribute"/>, com os primeiros valores fixos.</summary>
internal sealed class InlineSincronizacaoAutoDataAttribute : InlineAutoDataAttribute
{
    public InlineSincronizacaoAutoDataAttribute(params object[] valores)
        : base(new SincronizacaoAutoDataAttribute(), valores)
    {
    }
}
