namespace ControleFinanceiro.Application.OpenFinance;

/// <summary>
/// Por que a <see cref="IFonteOpenFinance"/> não leu. A <see cref="Mensagem"/> é o texto que a API devolve ao usuário; a
/// saída para o modelo usa só o <see cref="Tipo"/>.
/// </summary>
/// <param name="Tipo">O motivo fixo.</param>
/// <param name="Mensagem">Nunca traz o corpo da resposta do provedor nem um dado das transações.</param>
public sealed record class FalhaOpenFinance(TipoFalhaOpenFinance Tipo, string Mensagem);
