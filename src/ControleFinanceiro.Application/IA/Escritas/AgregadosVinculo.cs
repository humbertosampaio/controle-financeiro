using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.IA.Escritas;

/// <summary>O que está gravado e de que a regra do vínculo precisa para vincular a transação à despesa.</summary>
/// <param name="DespesaQueUsaATransacao">A despesa que já usa a transação, se houver.</param>
/// <param name="TransferenciasProprias">Todas as transferências próprias do usuário, vigentes e desfeitas.</param>
/// <param name="EmpresasUsuario">Todas as empresas do usuário.</param>
/// <param name="CartoesUsuario">Todos os cartões do usuário.</param>
public sealed record AgregadosVinculo(
    Transacao Transacao,
    Despesa Despesa,
    Maybe<Despesa> DespesaQueUsaATransacao,
    TransferenciasProprias TransferenciasProprias,
    EmpresasUsuario EmpresasUsuario,
    CartoesUsuario CartoesUsuario);
