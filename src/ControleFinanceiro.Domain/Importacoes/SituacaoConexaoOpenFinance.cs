using Ardalis.SmartEnum;

namespace ControleFinanceiro.Domain.Importacoes;

/// <summary>A situação de uma conexão do Open Finance na última atualização que a fonte fez nela.</summary>
public sealed class SituacaoConexaoOpenFinance : SmartEnum<SituacaoConexaoOpenFinance>
{
    /// <summary>A última atualização terminou, e os dados estão em dia.</summary>
    public static readonly SituacaoConexaoOpenFinance Atualizada = new(nameof(Atualizada), 0);

    /// <summary>A fonte está atualizando a conexão: os dados podem estar incompletos.</summary>
    public static readonly SituacaoConexaoOpenFinance Atualizando = new(nameof(Atualizando), 1);

    /// <summary>A última atualização falhou: os dados são os da atualização anterior.</summary>
    public static readonly SituacaoConexaoOpenFinance Desatualizada = new(nameof(Desatualizada), 2);

    /// <summary>O consentimento venceu ou foi revogado, ou o banco pede ação do usuário: ele precisa renovar a autorização.</summary>
    public static readonly SituacaoConexaoOpenFinance Expirada = new(nameof(Expirada), 3);

    /// <summary>A última atualização terminou, mas sem alguns dados: o que faltou é o da atualização anterior.</summary>
    public static readonly SituacaoConexaoOpenFinance AtualizadaParcialmente = new(nameof(AtualizadaParcialmente), 4);

    private SituacaoConexaoOpenFinance(string name, int value) : base(name, value)
    {
    }
}
