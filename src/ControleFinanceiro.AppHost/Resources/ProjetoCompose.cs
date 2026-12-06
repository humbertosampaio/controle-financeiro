namespace ControleFinanceiro.AppHost.Resources;

/// <summary>Os labels com que o Docker Desktop agrupa os containers do AppHost no projeto do Compose.</summary>
internal static class ProjetoCompose
{
    private const string LabelProjeto = "com.docker.compose.project=controle-financeiro";

    /// <summary>Os argumentos do <c>docker run</c> que põem o container no projeto, como o serviço <paramref name="servico"/>.</summary>
    internal static string[] Labels(string servico) => ["--label", LabelProjeto, "--label", $"com.docker.compose.service={servico}"];
}
