using ControleFinanceiro.Application.Importacoes;
using ControleFinanceiro.Domain.Importacoes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.OpenFinance;

/// <summary>Uma conta da conexão, como a sincronização a deixou.</summary>
/// <param name="Importacao">O relato da importação gravada, ou a recusa, quando nada foi gravado na conta.</param>
public sealed record class ContaSincronizadaDto(ContaOpenFinance Conta, Result<ExtratoImportadoDto, RecusaOrigemDto> Importacao);
