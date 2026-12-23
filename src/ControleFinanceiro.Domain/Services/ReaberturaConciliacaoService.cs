using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Desfaz em memória o vínculo da conciliação da despesa prevista pela recorrente, para a avaliação do agente ler o mês
/// como se ele ainda estivesse aberto. A adiada já paga pela fatura volta a pendente antes de perder a cobrança; as
/// outras despesas da mesma fatura ficam como estão. Só a despesa muda, e a transação é apenas lida. Quem chama nunca
/// grava o resultado.
/// </summary>
public static class ReaberturaConciliacaoService
{
    /// <param name="transacaoConciliada">A <see cref="Despesa.TransacaoConciliada"/> da despesa.</param>
    /// <exception cref="ArgumentException">
    /// Quando a transação é de outro usuário ou não é a que a conciliação vinculou à despesa: é bug de quem chama.
    /// </exception>
    public static UnitResult<Erro> Reabrir(Despesa despesa, Transacao transacaoConciliada)
    {
        transacaoConciliada.ConferirDono(despesa.IdUsuario, nameof(transacaoConciliada));

        if (despesa.TransacaoConciliada != transacaoConciliada.Id)
            throw new ArgumentException("A transação não é a que a conciliação vinculou à despesa.", nameof(transacaoConciliada));

        return despesa
            .PrepararReabertura()
            .Bind(() => VinculoTransacaoService.DesfazerVinculo(transacaoConciliada, despesa));
    }
}
