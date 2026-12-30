using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Application.IA.Saida;

namespace ControleFinanceiro.Application.IA.Leituras;

/// <summary>Diz ao modelo se o worker já tratou os eventos gravados. Não depende do usuário atual.</summary>
public sealed class ProcessamentoEventosParaModeloService
{
    private readonly IEventosPendentes _eventosPendentes;

    public ProcessamentoEventosParaModeloService(IEventosPendentes eventosPendentes)
    {
        _eventosPendentes = eventosPendentes;
    }

    public async Task<ProcessamentoEventosParaModelo> VerificarAsync(CancellationToken cancellationToken)
    {
        EventosPendentesDto contagem = await _eventosPendentes.ContarAsync(cancellationToken);

        return ProcessamentoEventosParaModelo.De(contagem);
    }
}
