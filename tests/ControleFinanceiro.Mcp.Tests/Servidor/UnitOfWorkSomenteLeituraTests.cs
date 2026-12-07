using ControleFinanceiro.Application;
using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Application.Conciliacao;
using ControleFinanceiro.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ControleFinanceiro.Mcp.Tests.Servidor;

/// <summary>
/// Com a <see cref="ModoAvaliacao"/> ligada, o servidor muda agregados em memória: o <see cref="IUnitOfWork"/> recusa toda
/// gravação, para uma ferramenta que grave, se um dia entrar nesse modo, falhar em vez de levar a reabertura ao banco. Sem
/// Docker: só o registro, sem conexão.
/// </summary>
public sealed class UnitOfWorkSomenteLeituraTests
{
    [Fact]
    public async Task CommitAsync_Quando_SomenteLeitura_Deve_LancarExcecao()
    {
        await using ServiceProvider servicos = MontarPersistenciaSomenteLeitura();
        IUnitOfWork sut = servicos.GetRequiredService<IUnitOfWork>();

        Func<Task> commit = () => sut.CommitAsync(CancellationToken.None);

        await commit.Should().ThrowExactlyAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task BeginTransactionAsync_Quando_SomenteLeitura_Deve_LancarExcecao()
    {
        await using ServiceProvider servicos = MontarPersistenciaSomenteLeitura();
        IUnitOfWork sut = servicos.GetRequiredService<IUnitOfWork>();

        Func<Task> transacao = () => sut.BeginTransactionAsync(CancellationToken.None);

        await transacao.Should().ThrowExactlyAsync<InvalidOperationException>();
    }

    /// <summary>A Application e a Persistence como o servidor as registra, com a flag ligada como o agente a liga.</summary>
    private static ServiceProvider MontarPersistenciaSomenteLeitura()
    {
        IConfiguration configuracao = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:controlefinanceiro"] = "Host=localhost;Database=sem-conexao",
                [Features.ObterChave(Features.ModoAvaliacao)] = bool.TrueString,
            })
            .Build();

        return new ServiceCollection()
            .AddSingleton(configuracao)
            .AddApplication()
            .AddInfrastructurePersistence(configuracao)
            .BuildServiceProvider();
    }
}
