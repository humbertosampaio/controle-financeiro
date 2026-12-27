using ControleFinanceiro.Domain.Empresas;

namespace ControleFinanceiro.WebApi.Endpoints.Empresas.ListarMovimentosDoMes;

/// <param name="Movimentos">Pela data da transação.</param>
public sealed record class ListarMovimentosEmpresaDoMesResponse(
    IReadOnlyList<ListarMovimentosEmpresaDoMesResponse.Movimento> Movimentos)
{
    /// <param name="Tipo">
    /// O código do tipo do movimento: o da <see cref="TipoMovimentoEmpresa.Renda"/>, do
    /// <see cref="TipoMovimentoEmpresa.Aporte"/>, da <see cref="TipoMovimentoEmpresa.DevolucaoAporte"/>, a entrada que o
    /// usuário marcou, ou do <see cref="TipoMovimentoEmpresa.EmUso"/>, a transação que já pagou uma despesa ou uma fatura, ou
    /// que está numa transferência própria.
    /// </param>
    public sealed record class Movimento(
        Guid IdEmpresa,
        string RazaoSocial,
        int Tipo,
        ListarMovimentosEmpresaDoMesResponse.Transacao Transacao);

    /// <param name="Valor">Com sinal: negativo é saída.</param>
    /// <param name="Contraparte">Só quando o banco a informa.</param>
    public sealed record class Transacao(
        Guid Id,
        Guid IdConta,
        DateOnly Data,
        decimal Valor,
        string Descricao,
        string? Contraparte);
}
