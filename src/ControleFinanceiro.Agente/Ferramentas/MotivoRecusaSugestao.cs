using Ardalis.SmartEnum;

namespace ControleFinanceiro.Agente.Ferramentas;

/// <summary>Por que a ferramenta local recusou o registro do modelo. É o único retorno da recusa: nenhum texto livre volta.</summary>
public sealed class MotivoRecusaSugestao : SmartEnum<MotivoRecusaSugestao>
{
    /// <summary>A transação não veio da listagem das sem vínculo desta conversa.</summary>
    public static readonly MotivoRecusaSugestao TransacaoDesconhecida = new("TransacaoDesconhecida", 0);

    /// <summary>A despesa não veio da listagem das pendentes desta conversa.</summary>
    public static readonly MotivoRecusaSugestao DespesaDesconhecida = new("DespesaDesconhecida", 1);

    public static readonly MotivoRecusaSugestao ConfiancaInvalida = new("ConfiancaInvalida", 2);

    /// <summary>Um critério fora da lista, ou nenhum critério.</summary>
    public static readonly MotivoRecusaSugestao CriterioInvalido = new("CriterioInvalido", 3);

    public static readonly MotivoRecusaSugestao MotivoVazio = new("MotivoVazio", 4);

    /// <summary>A despesa já foi sugerida para outra transação.</summary>
    public static readonly MotivoRecusaSugestao DespesaJaSugerida = new("DespesaJaSugerida", 5);

    /// <summary>A transação já tem uma sugestão ou já foi registrada sem sugestão.</summary>
    public static readonly MotivoRecusaSugestao TransacaoJaAvaliada = new("TransacaoJaAvaliada", 6);

    /// <summary>A prévia do vínculo no servidor recusou o par, como a despesa já paga ou a origem que não serve a ela.</summary>
    public static readonly MotivoRecusaSugestao VinculoIncompativel = new("VinculoIncompativel", 7);

    /// <summary>O servidor falhou na prévia do vínculo: o par não foi conferido, e a transação fica sem avaliação.</summary>
    public static readonly MotivoRecusaSugestao PreviaIndisponivel = new("PreviaIndisponivel", 8);

    /// <summary>
    /// Uma alternativa que não veio da listagem das pendentes, repetida, acima do máximo ou cujo par a prévia recusou.
    /// </summary>
    public static readonly MotivoRecusaSugestao AlternativaInvalida = new("AlternativaInvalida", 9);

    private MotivoRecusaSugestao(string name, int value) : base(name, value)
    {
    }
}
