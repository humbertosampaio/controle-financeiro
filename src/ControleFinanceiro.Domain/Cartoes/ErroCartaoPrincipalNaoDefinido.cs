using ControleFinanceiro.Domain.Shared;

namespace ControleFinanceiro.Domain.Cartoes;

/// <summary>
/// A fatura traz o pagamento da fatura anterior, que é do cartão principal, e o banco dela não tem principal vigente.
/// </summary>
public sealed class ErroCartaoPrincipalNaoDefinido : Erro
{
    public static readonly ErroCartaoPrincipalNaoDefinido Instancia = new();

    internal ErroCartaoPrincipalNaoDefinido()
        : base(
            "Cartoes.PrincipalNaoDefinido",
            "A fatura traz o pagamento da fatura anterior, e o banco dela não tem cartão principal; defina o principal antes de importar.")
    {
    }
}
