namespace ControleFinanceiro.WebApi.Endpoints.Usuarios.AdicionarConta;

public sealed record class AdicionarContaRequest
{
    /// <summary>Vem da rota, que vence o corpo.</summary>
    public Guid IdUsuario { get; init; }

    /// <summary>Código COMPE do banco, com os 3 dígitos, como o do <see cref="Domain.Shared.ValueObjects.Banco.C6"/>.</summary>
    public string Banco { get; init; } = string.Empty;

    /// <summary>Código do <see cref="Domain.Contas.TipoConta"/>.</summary>
    public int Tipo { get; init; }

    public string Sufixo { get; init; } = string.Empty;
}
