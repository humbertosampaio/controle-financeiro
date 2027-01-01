using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Domain.Transferencias;

/// <summary>
/// A saída e a entrada que podem ser a mesma transferência, com as transações inteiras e a prova, para a regra que escolhe os
/// pares comparar as contas e as datas. O par gravado, só com os ids, é o <see cref="ParTransferenciaPropria"/>.
/// </summary>
public sealed record ParPossivelTransferenciaPropria(
    TransacaoConta Saida,
    TransacaoConta Entrada,
    ProvaTransferenciaPropria Prova)
{
    public bool TemMesmaData => Saida.Data == Entrada.Data;

    /// <summary>
    /// Verdadeiro quando nada distingue o par de um dos outros: as saídas têm os mesmos dados, e as entradas também
    /// (<see cref="TransacaoConta.TemMesmosDadosQue"/>). O par tem os mesmos dados que ele próprio.
    /// </summary>
    public bool TemMesmosDadosQueAlgum(IEnumerable<ParPossivelTransferenciaPropria> outros) =>
        outros.Any(outro => Saida.TemMesmosDadosQue(outro.Saida) && Entrada.TemMesmosDadosQue(outro.Entrada));

    /// <summary>O par só com os ids, como a transferência o grava.</summary>
    public ParTransferenciaPropria ObterParTransferenciaPropria() => ParTransferenciaPropria.Criar(Saida.Id, Entrada.Id).Value;
}
