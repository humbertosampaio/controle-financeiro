using ControleFinanceiro.Domain.Importacoes;

namespace ControleFinanceiro.Application.OpenFinance;

/// <summary>Uma conexão do Open Finance e as contas dela sincronizadas, na ordem da fonte.</summary>
public sealed record class ConexaoSincronizadaDto(ConexaoOpenFinance Conexao, IReadOnlyList<ContaSincronizadaDto> Contas);
