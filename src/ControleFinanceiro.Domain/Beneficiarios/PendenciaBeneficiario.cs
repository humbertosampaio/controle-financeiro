using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Beneficiarios;

/// <summary>
/// Um texto de beneficiário das transações do usuário que ainda não é alias de nenhum beneficiário: um item da fila que o
/// usuário resolve cadastrando o alias.
/// </summary>
public sealed class PendenciaBeneficiario : ValueObject
{
    /// <summary>O alias que falta, com o texto normalizado: em maiúsculas e sem acento.</summary>
    public Alias Texto { get; }

    /// <summary>Quantas saídas trazem o texto.</summary>
    public int QuantidadeTransacoes { get; }

    /// <summary>A data da saída mais recente com o texto.</summary>
    public DateOnly DataMaisRecente { get; }

    /// <remarks>Interno porque só o <see cref="Services.AliasesBeneficiarioPendentesService"/> conta as saídas de cada texto.</remarks>
    internal PendenciaBeneficiario(Alias texto, int quantidadeTransacoes, DateOnly dataMaisRecente)
    {
        Texto = texto;
        QuantidadeTransacoes = quantidadeTransacoes;
        DataMaisRecente = dataMaisRecente;
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Texto;
        yield return QuantidadeTransacoes;
        yield return DataMaisRecente;
    }
}
