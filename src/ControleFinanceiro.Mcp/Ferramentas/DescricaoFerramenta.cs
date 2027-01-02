namespace ControleFinanceiro.Mcp.Ferramentas;

/// <summary>As frases que a descrição de mais de uma ferramenta diz ao modelo.</summary>
internal static class DescricaoFerramenta
{
    /// <summary>O que o campo <c>aConferir</c> das listagens de despesas quer dizer.</summary>
    public const string AConferir = "O campo aConferir verdadeiro diz que a fatura do cartão que vence no mês já foi importada e nenhuma compra dela está ligada à despesa: ou a compra não houve, ou já está na fatura como despesa avulsa, ou está entre as transações sem vínculo e pode ser vinculada a esta despesa.";

    /// <summary>O que o vínculo faz com a despesa que ainda não tem linha gravada.</summary>
    public const string GravacaoPrevista = "A despesa prevista, que ainda não estava gravada, é gravada com o vínculo.";

    /// <summary>Como a prévia pede para mostrar o resumo: fora do bloco de código, o markdown do cliente junta as linhas.</summary>
    public const string MostrarResumo = "mostre o resumo ao usuário num bloco de código, com as linhas como vieram";

    /// <summary>Como o resumo da prévia volta na confirmação.</summary>
    public const string ResumoSemAlteracao = "sem alteração, com as mesmas quebras de linha e linhas vazias";
}
