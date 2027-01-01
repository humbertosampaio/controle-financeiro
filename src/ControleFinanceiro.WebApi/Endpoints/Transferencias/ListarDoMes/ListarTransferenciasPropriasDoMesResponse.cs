using ControleFinanceiro.Domain.Transferencias;

namespace ControleFinanceiro.WebApi.Endpoints.Transferencias.ListarDoMes;

/// <param name="TransferenciasProprias">As transferências vigentes, pela data da saída e da entrada.</param>
/// <param name="Candidatos">Os pares possíveis que a regra não decide sozinha, na mesma ordem.</param>
/// <param name="Desfeitas">As transferências que o usuário desfez e pode refazer, na mesma ordem.</param>
public sealed record class ListarTransferenciasPropriasDoMesResponse(
    IReadOnlyList<ListarTransferenciasPropriasDoMesResponse.TransferenciaPropria> TransferenciasProprias,
    IReadOnlyList<ListarTransferenciasPropriasDoMesResponse.Candidato> Candidatos,
    IReadOnlyList<ListarTransferenciasPropriasDoMesResponse.TransferenciaPropria> Desfeitas)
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
    /// <param name="EvidenciaSaida">
    /// O código do que a contraparte da saída diz da conta da entrada: o da <see cref="EvidenciaContaPropria.Comprovada"/>, da
    /// <see cref="EvidenciaContaPropria.TitularidadeNaoInformada"/> ou do <see cref="EvidenciaContaPropria.BancoNaoInformado"/>.
    /// O par com a contraditória não é candidato.
    /// </param>
    /// <param name="EvidenciaEntrada">O mesmo, do que a contraparte da entrada diz da conta da saída.</param>
    /// <param name="TemMesmaData">Se as duas transações têm a mesma data.</param>
    public sealed record class Candidato(
        decimal Valor,
        ListarTransferenciasPropriasDoMesResponse.Transacao Saida,
        ListarTransferenciasPropriasDoMesResponse.Transacao Entrada,
        bool EhParUnico,
        int EvidenciaSaida,
        int EvidenciaEntrada,
        bool TemMesmaData);

    /// <param name="Contraparte">Só quando o banco a informa.</param>
    public sealed record class Transacao(
        Guid Id,
        Guid IdConta,
        DateOnly Data,
        string Descricao,
        string? Contraparte);
}
