using Microsoft.Extensions.Configuration;

namespace ControleFinanceiro.Observabilidade;

/// <summary>
/// Confere a seção do Serilog antes de o host montar o logger, que estoura sem dizer o que corrigir. Cada falha sai como a
/// das opções validadas (<c>&lt;chave&gt;: &lt;mensagem&gt;</c>), sem o valor encontrado, que pode ser uma chave de API.
/// </summary>
public static class ConfiguracaoLog
{
    public const string SecaoSinks = "Serilog:WriteTo";
    private const string ChaveNome = "Name";

    /// <summary>
    /// Os sinks sem nome: o Serilog precisa dele para saber o que criar. A seção incompleta costuma ser um User Secret ou uma
    /// variável de ambiente que sobrou de um sink que o <c>appsettings.json</c> não declara.
    /// </summary>
    public static IReadOnlyList<string> Falhas(IConfiguration configuracao)
    {
        return configuracao
            .GetSection(SecaoSinks)
            .GetChildren()
            .Where(sink => string.IsNullOrWhiteSpace(sink[ChaveNome]))
            .Select(sink => $"{ConfigurationPath.Combine(sink.Path, ChaveNome)}: o sink não tem o nome. "
                + "Declare o sink completo no appsettings.json ou tire a configuração que sobrou nos User Secrets ou nas variáveis de ambiente.")
            .ToArray();
    }
}
