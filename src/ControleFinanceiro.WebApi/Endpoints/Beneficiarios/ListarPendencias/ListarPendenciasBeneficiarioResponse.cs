using ControleFinanceiro.Domain.Beneficiarios;

namespace ControleFinanceiro.WebApi.Endpoints.Beneficiarios.ListarPendencias;

/// <param name="Pendencias">Os textos sem alias, da pendência mais recente à mais antiga.</param>
public sealed record class ListarPendenciasBeneficiarioResponse(IReadOnlyList<ListarPendenciasBeneficiarioResponse.Pendencia> Pendencias)
{
    /// <param name="Texto">
    /// O texto normalizado, em maiúsculas e sem acento: cadastrado como alias, ele resolve todas as grafias do mesmo texto.
    /// </param>
    /// <param name="QuantidadeTransacoes">Quantas saídas trazem o texto.</param>
    /// <param name="DataMaisRecente">A data da saída mais recente com o texto.</param>
    public sealed record class Pendencia(string Texto, int QuantidadeTransacoes, DateOnly DataMaisRecente)
    {
        public static Pendencia De(PendenciaBeneficiario pendencia) =>
            new(pendencia.Texto.TextoNormalizado, pendencia.QuantidadeTransacoes, pendencia.DataMaisRecente);
    }
}
