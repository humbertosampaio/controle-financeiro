namespace ControleFinanceiro.Domain.Importacoes;

/// <summary>
/// O id que a fonte do Open Finance dá a uma conta ou a um cartão, opaco: só serve para pedir a leitura dele na mesma
/// sincronização. Não vai ao modelo nem é gravado, porque muda quando o usuário renova a autorização.
/// </summary>
public sealed class ReferenciaOpenFinance : SimpleValueObject<string>
{
    private ReferenciaOpenFinance(string value) : base(value)
    {
    }

    public static Result<ReferenciaOpenFinance> Criar(string? referencia)
    {
        return string.IsNullOrWhiteSpace(referencia)
            ? Result.Failure<ReferenciaOpenFinance>("A referência da origem do Open Finance é obrigatória")
            : new ReferenciaOpenFinance(referencia.Trim());
    }

    public static explicit operator ReferenciaOpenFinance(string? referencia) => Criar(referencia).Value;
}
