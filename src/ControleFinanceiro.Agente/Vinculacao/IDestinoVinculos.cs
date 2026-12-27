namespace ControleFinanceiro.Agente.Vinculacao;

/// <summary>
/// Para onde vai cada vínculo que o agente gravou. Recebe um por vez, assim que é gravado: se o agente parar no meio, o
/// que o servidor já confirmou foi mostrado. A entrega não se cancela, para o Ctrl+C não esconder um vínculo que está no banco.
/// </summary>
public interface IDestinoVinculos
{
    Task EntregarAsync(VinculoAutomaticoGravado vinculo);

    Task EntregarAsync(VinculoEscolhidoGravado vinculo);
}
