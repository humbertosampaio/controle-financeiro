using ControleFinanceiro.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Metadata;

namespace ControleFinanceiro.SaidaModelo.Tests.Arquitetura;

/// <summary>
/// O agregado vem do banco inteiro (decisão da #36): toda navegação de coleção do modelo do EF é carregada com quem a
/// declara, pelo <c>AutoInclude()</c> ou pela convenção do <c>OwnsMany</c>. Como não há navegação entre agregados, toda
/// coleção está dentro de um agregado, e a de entidade interna também conta. Montar o modelo não abre conexão.
/// </summary>
public sealed class AgregadoCarregadoInteiroTests
{
    [Fact]
    public void NavegacoesColecao_Deve_SerCarregadasComAgregado()
    {
        using ControleFinanceiroDbContext contexto = new ControleFinanceiroDesignTimeDbContextFactory().CreateDbContext([]);
        INavigationBase[] colecoes = contexto.Model.GetEntityTypes()
            .SelectMany(tipo => tipo.GetDeclaredNavigations().Cast<INavigationBase>().Concat(tipo.GetDeclaredSkipNavigations()))
            .Where(navegacao => navegacao.IsCollection)
            .ToArray();

        colecoes.Should().NotBeEmpty();
        colecoes
            .Where(navegacao => !navegacao.IsEagerLoaded)
            .Select(navegacao => $"{navegacao.DeclaringEntityType.ClrType.Name}.{navegacao.Name}")
            .Should().BeEmpty();
    }
}
