namespace ControleFinanceiro.WebApi.Endpoints.Usuarios.AlterarPapelCartao;

public sealed record class AlterarPapelCartaoRequest
{
    /// <summary>Vem da rota, que vence o corpo.</summary>
    public Guid IdUsuario { get; init; }

    /// <summary>Vem da rota, que vence o corpo.</summary>
    public Guid IdCartao { get; init; }

    /// <summary>Código do <see cref="Domain.Cartoes.PapelCartao"/>.</summary>
    public int Papel { get; init; }
}
