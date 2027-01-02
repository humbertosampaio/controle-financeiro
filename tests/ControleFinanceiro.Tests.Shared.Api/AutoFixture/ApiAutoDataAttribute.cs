using AutoFixture.Xunit2;

namespace ControleFinanceiro.Tests.Shared.Api.AutoFixture;

public sealed class ApiAutoDataAttribute : AutoDataAttribute
{
    public ApiAutoDataAttribute() : base(ApiFixture.Create)
    {
    }
}
