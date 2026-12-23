namespace ControleFinanceiro.Domain.Despesas;

/// <summary>O que o <see cref="Services.VinculoTransacaoService.Vincular"/> fez.</summary>
/// <param name="RefezVinculoDesfeito">Se o vínculo já tinha sido desfeito e foi refeito agora.</param>
public sealed record class VinculoTransacao(bool RefezVinculoDesfeito);
