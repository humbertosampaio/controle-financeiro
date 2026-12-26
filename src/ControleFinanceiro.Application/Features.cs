using Microsoft.Extensions.Configuration;
using Microsoft.FeatureManagement;

namespace ControleFinanceiro.Application;

/// <summary>
/// As feature flags que a aplicação expõe, lidas pelo <c>Microsoft.FeatureManagement</c> na <see cref="Secao"/> da
/// configuração.
/// </summary>
public static class Features
{
    /// <summary>A seção da configuração com o valor de cada flag.</summary>
    public const string Secao = "FeatureManagement";

    /// <summary>O modo de avaliação do agente: <see cref="Conciliacao.ModoAvaliacao"/>.</summary>
    public const string ModoAvaliacao = "ModoAvaliacao";

    /// <summary>
    /// A ferramenta que grava as sugestões do agente sem perguntar ao usuário: <see cref="IA.Tools.VincularAutomaticamente"/>.
    /// Fica desligada no <c>appsettings.json</c> do servidor MCP, e só o agente a liga, no processo que ele inicia. O
    /// <see cref="ModoAvaliacao"/> a vence.
    /// </summary>
    public const string VinculoAutomatico = "VinculoAutomatico";

    /// <summary>A chave da flag na configuração.</summary>
    public static string ObterChave(string feature) => ConfigurationPath.Combine(Secao, feature);

    /// <summary>A chave da flag como variável de ambiente, com o <c>__</c> que separa as seções nela.</summary>
    public static string ObterVariavelAmbiente(string feature) => $"{Secao}__{feature}";

    /// <summary>
    /// Avalia a flag na configuração pelo próprio <see cref="FeatureManager"/>, como o <see cref="IFeatureManager"/> do DI
    /// a avalia, para o que se decide antes de haver o <see cref="IServiceProvider"/>, como a lista de ferramentas do
    /// servidor MCP: as duas leituras concordam em qualquer forma de declarar a flag.
    /// </summary>
    public static Task<bool> IsEnabledAsync(IConfiguration configuracao, string feature) =>
        new FeatureManager(new ConfigurationFeatureDefinitionProvider(configuracao)).IsEnabledAsync(feature);
}
