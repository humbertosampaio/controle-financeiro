using ControleFinanceiro.Agente.Ferramentas;
using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Transacoes;
using CSharpFunctionalExtensions;
using System.Text.Json.Nodes;

namespace ControleFinanceiro.Agente.Avaliacao;

/// <summary>Lê o gabarito que o servidor em modo de avaliação devolveu, pelas chaves dos tipos de saída dele.</summary>
public static class GabaritoConciliacao
{
    /// <summary>Os pares do gabarito. Falha, com o motivo, quando o resultado não traz a lista.</summary>
    public static Result<IReadOnlyList<VinculoEsperado>> Ler(object? resultado)
    {
        JsonObject? conteudo = ResultadoFerramentaServidor.Ler(resultado);

        return ResultadoFerramentaServidor
            .LerLista(FerramentasPermitidas.Gabarito, conteudo, VinculosConciliadosDoMesParaModelo.Campos.Vinculos)
            .Map(LerVinculos);
    }

    private static IReadOnlyList<VinculoEsperado> LerVinculos(JsonArray vinculos)
    {
        return vinculos
            .Select(vinculo => Vinculo(vinculo!.AsObject()))
            .ToArray();
    }

    private static VinculoEsperado Vinculo(JsonObject vinculo)
    {
        return new VinculoEsperado(
            IdTransacao.From(vinculo[VinculoConciliadoParaModelo.Campos.IdTransacao]!.GetValue<Guid>()),
            IdDespesa.From(vinculo[VinculoConciliadoParaModelo.Campos.IdDespesa]!.GetValue<Guid>()),
            vinculo[VinculoConciliadoParaModelo.Campos.DespesaNoMes]!.GetValue<bool>(),
            vinculo[VinculoConciliadoParaModelo.Campos.TransacaoNoMes]!.GetValue<bool>(),
            vinculo[VinculoConciliadoParaModelo.Campos.ApenasDocumento]!.GetValue<bool>());
    }
}
