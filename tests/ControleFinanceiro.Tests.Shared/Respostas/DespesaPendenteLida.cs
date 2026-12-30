using System.Text.Json.Nodes;

namespace ControleFinanceiro.Tests.Shared.Respostas;

/// <summary>Uma despesa que aguarda vínculo, com o beneficiário, como o modelo a recebe.</summary>
public sealed class DespesaPendenteLida
{
    public DespesaDoMesLida Despesa { get; }
    public BeneficiarioLido Beneficiario { get; }
    public bool? AConferir { get; }

    public DespesaPendenteLida(JsonObject json)
    {
        Despesa = new DespesaDoMesLida(json["despesa"]!.AsObject());
        Beneficiario = new BeneficiarioLido(json["beneficiario"]!.AsObject());
        AConferir = json["aConferir"]?.GetValue<bool>();
    }
}
