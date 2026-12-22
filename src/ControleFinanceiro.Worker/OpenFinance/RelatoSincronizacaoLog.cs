using ControleFinanceiro.Application.Importacoes;
using ControleFinanceiro.Application.OpenFinance;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Worker.OpenFinance;

/// <summary>
/// Traduz o relato da sincronização para o log, como o <c>SincronizarResponse.Ler</c> o traduz para a resposta: os avisos
/// e as recusas como <c>Warning</c>, as contagens num <c>Information</c> e a falha da sincronização inteira como
/// <c>Error</c>. Vão o banco, o tipo da origem, os códigos e os textos fixos do domínio, nunca descrição, valor, final de
/// conta ou de cartão, nem texto de lançamento.
/// </summary>
internal static class RelatoSincronizacaoLog
{
    private const string OrigemConta = "conta";
    private const string OrigemCartao = "cartão";

    public static void Registrar(ILogger logger, SincronizacaoDto sincronizacao)
    {
        foreach (ConexaoSincronizadaDto conexao in sincronizacao.Conexoes)
            RegistrarConexao(logger, conexao);

        IReadOnlyList<ConexaoSincronizadaDto> conexoes = sincronizacao.Conexoes;
        ContaSincronizadaDto[] contas = conexoes.SelectMany(c => c.Contas).ToArray();
        CartaoSincronizadoDto[] cartoes = conexoes.SelectMany(c => c.Cartoes).ToArray();
        FaturasCartaoDto[] faturasLidas = cartoes
            .Where(c => c.Leitura.IsSuccess)
            .Select(c => c.Leitura.Value)
            .ToArray();
        FaturaSincronizadaDto[] faturasNovas = faturasLidas.SelectMany(f => f.Novas).ToArray();
        int recusas = contas.Count(c => c.Importacao.IsFailure)
            + cartoes.Count(c => c.Leitura.IsFailure)
            + faturasNovas.Count(f => f.Importacao.IsFailure);

        logger.LogInformation(
            "Sincronização diária concluída: {Conexoes} conexões, {ContasGravadas} contas gravadas, {FaturasNovas} faturas novas, {FaturasJaImportadas} já importadas, {Recusas} recusas.",
            conexoes.Count,
            contas.Count(c => c.Importacao.IsSuccess),
            faturasNovas.Count(f => f.Importacao.IsSuccess),
            faturasLidas.Sum(f => f.JaImportadas),
            recusas);
    }

    public static void Registrar(ILogger logger, FalhaSincronizacao falha)
    {
        string mensagem = falha switch
        {
            FalhaSincronizacao.ListagemConexoesFalhou(FalhaOpenFinance falhaListagem) => falhaListagem.Mensagem,
            FalhaSincronizacao.PeriodoRecusado(var erro) => erro.Descricao,
            _ => throw new InvalidOperationException($"Falha da sincronização sem log mapeado: {falha.GetType().Name}"),
        };

        logger.LogError("A sincronização diária não rodou: {TipoFalha} {Mensagem}", falha.GetType().Name, mensagem);
    }

    private static void RegistrarConexao(ILogger logger, ConexaoSincronizadaDto conexao)
    {
        Banco banco = conexao.Conexao.Banco;
        RegistrarAviso(logger, banco, conexao.Autorizacao);
        RegistrarAviso(logger, banco, conexao.Consentimento);
        RegistrarAviso(logger, banco, conexao.Atualizacao);

        foreach (ContaSincronizadaDto conta in conexao.Contas)
        {
            conta.Importacao.Match(
                extrato => RegistrarAviso(logger, banco, extrato.SomaPeriodo),
                recusa => RegistrarRecusa(logger, banco, OrigemConta, recusa));
        }

        foreach (CartaoSincronizadoDto cartao in conexao.Cartoes)
        {
            cartao.Leitura.Match(
                faturas => RegistrarFaturas(logger, banco, faturas),
                recusa => RegistrarRecusa(logger, banco, OrigemCartao, recusa));
        }
    }

    private static void RegistrarFaturas(ILogger logger, Banco banco, FaturasCartaoDto faturas)
    {
        foreach (FaturaSincronizadaDto fatura in faturas.Novas)
        {
            fatura.Importacao.Match(
                importada => RegistrarAvisosFatura(logger, banco, importada),
                recusa => RegistrarRecusa(logger, banco, OrigemCartao, recusa));
        }
    }

    private static void RegistrarAvisosFatura(ILogger logger, Banco banco, FaturaImportadaDto fatura)
    {
        RegistrarAviso(logger, banco, fatura.PagamentoFaturaAnterior);
        RegistrarAviso(logger, banco, fatura.VencimentoCicloCartoes);
    }

    private static void RegistrarRecusa(ILogger logger, Banco banco, string origem, RecusaOrigemDto recusa)
    {
        logger.LogWarning(
            "Recusa na sincronização diária: {Banco}, {Origem}, {Codigo} {Mensagem}",
            banco,
            origem,
            recusa.Codigo,
            recusa.Mensagem);
    }

    private static void RegistrarAviso(ILogger logger, Banco banco, Result conferencia)
    {
        if (conferencia.IsFailure)
            logger.LogWarning("Aviso na sincronização diária: {Banco}, {Aviso}", banco, conferencia.Error);
    }
}
