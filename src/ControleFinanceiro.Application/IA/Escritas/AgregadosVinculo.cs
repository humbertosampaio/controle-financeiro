using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.IA.Escritas;

/// <summary>O que a regra do vínculo precisa para vincular a transação à despesa.</summary>
/// <param name="DespesaMes">A despesa no mês informado, gravada ou projetada.</param>
/// <param name="DespesaQueUsaATransacao">A despesa que já usa a transação, se houver.</param>
/// <param name="PagamentosFaturas">Todos os pagamentos de fatura do usuário.</param>
/// <param name="TransferenciasProprias">Todas as transferências próprias do usuário, vigentes e desfeitas.</param>
/// <param name="EmpresasUsuario">Todas as empresas do usuário.</param>
/// <param name="CartoesUsuario">Todos os cartões do usuário.</param>
public sealed record AgregadosVinculo(
    Transacao Transacao,
    DespesaMes DespesaMes,
    Maybe<Despesa> DespesaQueUsaATransacao,
    PagamentosFaturas PagamentosFaturas,
    TransferenciasProprias TransferenciasProprias,
    EmpresasUsuario EmpresasUsuario,
    CartoesUsuario CartoesUsuario)
{
    /// <summary>A despesa, quando ela ainda não está gravada; senão, vazia.</summary>
    public IReadOnlyCollection<Despesa> DespesasNovas => DespesaMes is DespesaMesProjetada projetada ? [projetada.Despesa] : [];
}
