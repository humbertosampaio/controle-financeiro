using ControleFinanceiro.Domain.Importacoes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.OpenFinance;

/// <summary>Um cartão da conexão, como a sincronização o deixou.</summary>
/// <param name="Leitura">As faturas lidas do cartão, ou a recusa, quando a leitura falhou e nada foi gravado no cartão.</param>
public sealed record class CartaoSincronizadoDto(CartaoOpenFinance Cartao, Result<FaturasCartaoDto, RecusaOrigemDto> Leitura);
