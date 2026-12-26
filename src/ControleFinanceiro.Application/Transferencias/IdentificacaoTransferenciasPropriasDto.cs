namespace ControleFinanceiro.Application.Transferencias;

/// <summary>O relato da identificação das transferências entre contas próprias, só com contagens, para o log do tratador.</summary>
/// <param name="QuantidadeTransferenciasRegistradas">Os pares conclusivos, registrados sem perguntar.</param>
/// <param name="QuantidadeCandidatosInconclusivos">Os outros pares possíveis, que a regra não decide sozinha.</param>
public sealed record IdentificacaoTransferenciasPropriasDto(
    int QuantidadeTransferenciasRegistradas,
    int QuantidadeCandidatosInconclusivos);
