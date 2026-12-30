namespace ControleFinanceiro.WebApi.Endpoints.Despesas.AlterarRecorrente;

public sealed record class AlterarDespesaRecorrenteRequest
{
    /// <summary>Vem da rota, que vence o corpo.</summary>
    public Guid IdUsuario { get; init; }

    /// <summary>Vem da rota, que vence o corpo.</summary>
    public Guid IdDespesaRecorrente { get; init; }

    /// <summary>
    /// O valor novo, maior que zero, já arredondado para centavos, que passa a valer para as despesas ainda só previstas e
    /// como referência da margem. Sem ele, o valor não muda.
    /// </summary>
    public decimal? Valor { get; init; }

    /// <summary>
    /// A <see cref="Domain.Despesas.MargemValor"/> nova, em porcentagem do valor da recorrente, de 0 a 100. Sem ela, a
    /// margem não muda.
    /// </summary>
    public decimal? MargemValor { get; init; }

    /// <summary>
    /// A categoria nova, que passa a valer para todas as despesas da recorrente. Sem ela, a categoria não muda.
    /// </summary>
    public Guid? IdCategoria { get; init; }

    /// <summary>O início novo. Sem ele, o início não muda.</summary>
    public InicioRecorrenteDto? Inicio { get; init; }
}
