using ControleFinanceiro.Domain.Shared;

namespace ControleFinanceiro.Domain.Transferencias;

/// <summary>A transferência entre contas próprias já foi desfeita pelo usuário.</summary>
public sealed class ErroTransferenciaPropriaJaDesfeita : Erro
{
    public static readonly ErroTransferenciaPropriaJaDesfeita Instancia = new();

    internal ErroTransferenciaPropriaJaDesfeita()
        : base("Transferencias.TransferenciaPropriaJaDesfeita", "A transferência entre contas próprias já foi desfeita.")
    {
    }
}
