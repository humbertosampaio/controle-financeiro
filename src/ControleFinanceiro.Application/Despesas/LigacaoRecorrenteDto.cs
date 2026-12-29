namespace ControleFinanceiro.Application.Despesas;

/// <summary>O que a ligação às recorrentes fez, só com contagens, para o log.</summary>
/// <param name="EstornosComCobranca">Os estornos registrados nas cobranças que eles devolveram, em todas as faturas importadas.</param>
/// <param name="EstornosSemCobranca">Os estornos sem cobrança reconhecida.</param>
/// <param name="ComprasLigadas">As compras ligadas às recorrentes, em todas as faturas importadas.</param>
public sealed record LigacaoRecorrenteDto(int EstornosComCobranca, int EstornosSemCobranca, int ComprasLigadas);
