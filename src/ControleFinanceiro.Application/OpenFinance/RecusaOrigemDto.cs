using ControleFinanceiro.Domain.Shared;

namespace ControleFinanceiro.Application.OpenFinance;

/// <summary>
/// Por que a sincronização não gravou uma conta ou um cartão da conexão: a recusa da importação ou a falha da leitura
/// pela <see cref="IFonteOpenFinance"/>. As outras origens da sincronização seguem.
/// </summary>
/// <param name="Codigo">O identificador estável da recusa: o código do <see cref="Erro"/> ou o tipo da falha.</param>
/// <param name="Mensagem">O texto para o usuário, que nunca traz o conteúdo dos lançamentos.</param>
public sealed record class RecusaOrigemDto(string Codigo, string Mensagem)
{
    public static RecusaOrigemDto De(Erro erro) => new(erro.Codigo, erro.Descricao);

    public static RecusaOrigemDto De(FalhaOpenFinance falha) => new(falha.Tipo.ToString(), falha.Mensagem);
}
