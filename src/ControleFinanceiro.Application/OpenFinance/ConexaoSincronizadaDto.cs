using ControleFinanceiro.Domain.Importacoes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.OpenFinance;

/// <summary>
/// Uma conexão do Open Finance, as conferências dela e as contas e os cartões dela sincronizados, cada lista na ordem da
/// fonte.
/// </summary>
/// <param name="Autorizacao">Falha, com a mensagem, quando a autorização da conexão expirou.</param>
/// <param name="Consentimento">Falha, com o aviso em texto, quando o consentimento vence em breve ou já venceu.</param>
/// <param name="Atualizacao">Falha, com o aviso em texto, quando a última atualização da conexão pode ter deixado o extrato ou as faturas incompletos.</param>
public sealed record class ConexaoSincronizadaDto(
    ConexaoOpenFinance Conexao,
    Result Autorizacao,
    Result Consentimento,
    Result Atualizacao,
    IReadOnlyList<ContaSincronizadaDto> Contas,
    IReadOnlyList<CartaoSincronizadoDto> Cartoes);
