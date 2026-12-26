using Microsoft.Extensions.DependencyInjection;
using Microsoft.FeatureManagement;

namespace ControleFinanceiro.Application.Conciliacao;

/// <summary>
/// A feature flag do modo de avaliação do agente: o servidor MCP sobe só de leitura, com os vínculos do usuário com as
/// despesas previstas reabertos em memória. Fica desligada no <c>appsettings.json</c> do servidor, que o Claude Code e
/// o Claude Desktop usam; só o agente a liga, pela variável de ambiente do processo que ele inicia
/// (<see cref="Features.ObterVariavelAmbiente"/>).
/// </summary>
public static class ModoAvaliacao
{
    /// <remarks>
    /// Síncrono porque serve às factories do DI. A flag vem da configuração, já carregada, e a avaliação não faz I/O.
    /// </remarks>
    public static bool EstaLigado(IServiceProvider provider) =>
        provider.GetRequiredService<IFeatureManager>().IsEnabledAsync(Features.ModoAvaliacao).GetAwaiter().GetResult();
}
