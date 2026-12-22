using ControleFinanceiro.Application.Importacoes;
using ControleFinanceiro.Domain.Cartoes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.OpenFinance;

/// <summary>Uma fatura nova do cartão, como a sincronização a deixou.</summary>
/// <param name="Importacao">O relato da importação gravada, ou a recusa, quando nada foi gravado da fatura.</param>
public sealed record class FaturaSincronizadaDto(VencimentoFatura Vencimento, Result<FaturaImportadaDto, RecusaOrigemDto> Importacao);
