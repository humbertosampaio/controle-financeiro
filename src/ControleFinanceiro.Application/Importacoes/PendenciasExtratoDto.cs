using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.Importacoes;

/// <summary>
/// O que o usuário precisa resolver antes de importar o extrato, para quem pediu a prévia montar a própria resposta.
/// </summary>
/// <param name="Conta">A conta do usuário com o banco, o tipo e o final do extrato; vazia quando ele precisa cadastrá-la antes de importar.</param>
/// <param name="Beneficiarios">
/// Os textos de beneficiário das saídas que ainda não são alias de nenhum beneficiário do usuário, um por forma
/// normalizada, na ordem do extrato.
/// </param>
public sealed record PendenciasExtratoDto(Maybe<ContaBancaria> Conta, IReadOnlyList<Alias> Beneficiarios);
