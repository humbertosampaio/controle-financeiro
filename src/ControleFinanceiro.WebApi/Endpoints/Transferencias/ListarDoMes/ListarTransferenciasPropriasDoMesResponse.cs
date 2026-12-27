namespace ControleFinanceiro.WebApi.Endpoints.Transferencias.ListarDoMes;

/// <param name="TransferenciasProprias">As transferências vigentes, pela data da saída e da entrada.</param>
/// <param name="Candidatos">Os pares possíveis que a regra não decide sozinha, na mesma ordem.</param>
public sealed record class ListarTransferenciasPropriasDoMesResponse(
    IReadOnlyList<ListarTransferenciasPropriasDoMesResponse.TransferenciaPropria> TransferenciasProprias,
    IReadOnlyList<ListarTransferenciasPropriasDoMesResponse.Candidato> Candidatos)
{
    /// <param name="Valor">O valor transferido, sem sinal: o mesmo nas duas transações.</param>
    public sealed record class TransferenciaPropria(
        Guid Id,
        decimal Valor,
        ListarTransferenciasPropriasDoMesResponse.Transacao Saida,
        ListarTransferenciasPropriasDoMesResponse.Transacao Entrada);

    /// <summary>Os quatro fatos dizem por que a regra não decidiu o par.</summary>
    /// <param name="Valor">O valor das duas transações, sem sinal.</param>
    /// <param name="EhParUnico">Falso quando uma das duas transações também pode formar par com outra.</param>
    /// <param name="SaidaMencionaUsuario">Se o texto da saída traz o nome do usuário.</param>
    /// <param name="EntradaMencionaUsuario">Se o texto da entrada traz o nome do usuário.</param>
    /// <param name="TemMesmaData">Se as duas transações têm a mesma data.</param>
    public sealed record class Candidato(
        decimal Valor,
        ListarTransferenciasPropriasDoMesResponse.Transacao Saida,
        ListarTransferenciasPropriasDoMesResponse.Transacao Entrada,
        bool EhParUnico,
        bool SaidaMencionaUsuario,
        bool EntradaMencionaUsuario,
        bool TemMesmaData);

    /// <param name="Contraparte">Só quando o banco a informa.</param>
    public sealed record class Transacao(
        Guid Id,
        Guid IdConta,
        DateOnly Data,
        string Descricao,
        string? Contraparte);
}
