namespace ControleFinanceiro.WebApi.Endpoints.Despesas.ConciliarParcelas;

/// <param name="Vinculadas">Quantas transações foram vinculadas a uma parcela.</param>
/// <param name="SemParcela">
/// Quantas saídas parceladas não acharam parcela livre que as aceite (o vínculo desfeito não se refaz), ou têm um texto
/// que ainda não é alias de nenhum beneficiário, e serão tentadas de novo na próxima chamada.
/// </param>
public sealed record class ConciliarParcelasResponse(int Vinculadas, int SemParcela);
