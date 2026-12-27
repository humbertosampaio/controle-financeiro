using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Transacoes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.IA.Escritas;

/// <summary>O que está gravado e de que a regra do vínculo precisa para ligar a transação à despesa.</summary>
/// <param name="DespesaQueUsaATransacao">A despesa que já usa a transação, se houver.</param>
/// <param name="CartoesUsuario">Todos os cartões do usuário.</param>
public sealed record AgregadosVinculo(
    Transacao Transacao,
    Despesa Despesa,
    Maybe<Despesa> DespesaQueUsaATransacao,
    CartoesUsuario CartoesUsuario);
