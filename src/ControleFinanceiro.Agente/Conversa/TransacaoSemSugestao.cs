using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Agente.Conversa;

/// <summary>Uma transação que o modelo registrou sem sugestão, com o motivo que ele deu.</summary>
public sealed record TransacaoSemSugestao(IdTransacao IdTransacao, TextoObrigatorio Motivo);
