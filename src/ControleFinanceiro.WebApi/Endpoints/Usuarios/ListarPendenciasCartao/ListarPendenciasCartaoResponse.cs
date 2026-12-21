using ControleFinanceiro.Domain.Cartoes;

namespace ControleFinanceiro.WebApi.Endpoints.Usuarios.ListarPendenciasCartao;

/// <param name="Pendencias">Os cartões cujo ciclo da fatura o usuário ainda não confirmou, por banco e final.</param>
public sealed record class ListarPendenciasCartaoResponse(IReadOnlyList<ListarPendenciasCartaoResponse.Pendencia> Pendencias)
{
    /// <param name="Banco">Código COMPE do banco emissor, com os 3 dígitos.</param>
    /// <param name="Sufixo">Os 4 últimos dígitos do cartão.</param>
    /// <param name="DiaVencimento">O dia de vencimento do ciclo atual, a confirmar.</param>
    /// <param name="DiaFechamento">O dia de fechamento do ciclo atual, a confirmar.</param>
    /// <param name="OrigemCicloFatura">
    /// O código da origem do ciclo: o do <see cref="OrigemCicloFatura.Padrao"/>, sem as datas da fatura na fonte, ou o do
    /// <see cref="OrigemCicloFatura.OpenFinance"/>, estimado das faturas.
    /// </param>
    public sealed record class Pendencia(
        Guid Id,
        string Banco,
        string Sufixo,
        int DiaVencimento,
        int DiaFechamento,
        int OrigemCicloFatura)
    {
        public static Pendencia De(Cartao cartao)
        {
            return new(
                cartao.Id,
                cartao.Banco,
                cartao.Sufixo,
                cartao.CicloFatura.DiaVencimento,
                cartao.CicloFatura.DiaFechamento,
                cartao.OrigemCicloFatura);
        }
    }
}
