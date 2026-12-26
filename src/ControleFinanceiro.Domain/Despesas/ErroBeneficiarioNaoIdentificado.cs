using ControleFinanceiro.Domain.Shared;

namespace ControleFinanceiro.Domain.Despesas;

/// <summary>
/// O texto da transação não é um alias do beneficiário da despesa: falta a prova objetiva de quem recebeu o dinheiro, e o
/// vínculo depende do usuário.
/// </summary>
public sealed class ErroBeneficiarioNaoIdentificado : Erro
{
    public static readonly ErroBeneficiarioNaoIdentificado Instancia = new();

    internal ErroBeneficiarioNaoIdentificado()
        : base("Despesas.BeneficiarioNaoIdentificado", "O texto da transação não identifica o beneficiário da despesa.")
    {
    }
}
