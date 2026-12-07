namespace ControleFinanceiro.AppHost.Resources;

/// <summary>
/// Imagem do Seq usada pelo AppHost. A mesma referência está em <c>seq.Dockerfile</c>, que o Dependabot observa; um teste
/// confere que as duas batem.
/// </summary>
internal static class SeqImagem
{
    internal const string Registro = "docker.io";
    internal const string Imagem = "datalust/seq";
    internal const string Tag = "2026.2.17775";

    internal const string Completa = $"{Registro}/{Imagem}:{Tag}";
}
