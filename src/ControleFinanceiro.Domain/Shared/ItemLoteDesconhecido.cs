namespace ControleFinanceiro.Domain.Shared;

/// <summary>A recusa do item que nenhum caso de um lote do domínio trata: é bug, pois os tipos de item são fechados.</summary>
internal static class ItemLoteDesconhecido
{
    /// <param name="nomeParametro">O nome do parâmetro que recebeu os itens, para a exceção apontá-lo.</param>
    public static ArgumentException CriarExcecao(object item, string nomeParametro) =>
        new($"Item de lote desconhecido: {item.GetType().Name}.", nomeParametro);
}
