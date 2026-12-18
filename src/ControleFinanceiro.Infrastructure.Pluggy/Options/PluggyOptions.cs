namespace ControleFinanceiro.Infrastructure.Pluggy.Options;

/// <summary>
/// A seção <c>Pluggy</c> da configuração do host que sincroniza: User Secrets na máquina de desenvolvimento, variáveis
/// de ambiente ou o cofre do servidor onde a aplicação rodar. É obrigatória no host que registra a Pluggy, e é
/// conferida na partida.
/// </summary>
public sealed record class PluggyOptions
{
    public const string Secao = "Pluggy";

    public required string ClientId { get; init; }

    public required string ClientSecret { get; init; }

    /// <summary>
    /// Os itemIds das conexões do MeuPluggy, copiados do Dashboard: a API não os lista. Mudam quando o usuário renova
    /// a autorização. O banco de cada um vem do conector do item.
    /// </summary>
    public required IReadOnlyList<Guid> Itens { get; init; }

    /// <summary>O endereço da API da Pluggy.</summary>
    public Uri Url { get; init; } = new("https://api.pluggy.ai");
}
