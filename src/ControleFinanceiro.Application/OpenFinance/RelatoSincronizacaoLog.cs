using ControleFinanceiro.Application.Importacoes;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;

namespace ControleFinanceiro.Application.OpenFinance;

/// <summary>
/// Traduz o relato da sincronização para o log, como o <c>SincronizarResponse.Ler</c> o traduz para a resposta: os avisos,
/// as recusas e o período recusado como <c>Warning</c>, as contagens num <c>Information</c> e a falha ao listar as
/// conexões como <c>Error</c>. Vão o banco, o tipo da origem, os códigos e as descrições dos erros, que podem citar o
/// final de uma conta ou de um cartão e o tipo da conta, nunca descrição de transação, valor nem texto de lançamento.
/// Cada conexão é registrada quando termina, porque a interrupção perderia o aviso da fatura já gravada, que a
/// sincronização seguinte pula. O aviso da fatura que não fecha com o total cobrado vai sem os valores e se repete em
/// cada sincronização que lê a fatura, enquanto ela não fechar.
/// </summary>
internal static class RelatoSincronizacaoLog
{
    private const string OrigemConexao = "conexão";
    private const string OrigemConta = "conta";
    private const string OrigemCartao = "cartão";

    public static void RegistrarContagens(ILogger logger, SincronizacaoDto sincronizacao)
    {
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
            "Sincronização concluída: {Conexoes} conexões, {ContasGravadas} contas gravadas, {FaturasNovas} faturas novas, {FaturasJaImportadas} já importadas, {Recusas} recusas.",
            conexoes.Count,
            contas.Count(c => c.Importacao.IsSuccess),
            faturasNovas.Count(f => f.Importacao.IsSuccess),
            faturasLidas.Sum(f => f.JaImportadas),
            recusas);
    }

    public static void RegistrarFalha(ILogger logger, FalhaSincronizacao falha)
    {
        switch (falha)
        {
            case FalhaSincronizacao.ListagemConexoesFalhou(var falhaListagem):
                logger.LogError(
                    "A sincronização não listou as conexões: {Codigo}, {Descricao}",
                    falhaListagem.Tipo,
                    falhaListagem.Mensagem);
                break;
            case FalhaSincronizacao.PeriodoRecusado(var erro):
                logger.LogWarning("A sincronização recusou o período: {Codigo}, {Descricao}", erro.Codigo, erro.Descricao);
                break;
            default:
                throw new InvalidOperationException($"Falha da sincronização sem log mapeado: {falha}");
        }
    }

    public static void RegistrarConexao(ILogger logger, ConexaoSincronizadaDto conexao)
    {
        Banco banco = conexao.Conexao.Banco;
        RegistrarAviso(logger, banco, OrigemConexao, conexao.Autorizacao);
        RegistrarAviso(logger, banco, OrigemConexao, conexao.Consentimento);
        RegistrarAviso(logger, banco, OrigemConexao, conexao.Atualizacao);

        foreach (ContaSincronizadaDto conta in conexao.Contas)
        {
            conta.Importacao.Match(
                extrato => RegistrarAviso(logger, banco, OrigemConta, extrato.SomaPeriodo),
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

        foreach (DiferencaTotalFatura diferenca in faturas.DiferencasTotal)
            RegistrarAviso(logger, banco, OrigemCartao, diferenca.AvisoSemValor);
    }

    private static void RegistrarAvisosFatura(ILogger logger, Banco banco, FaturaImportadaDto fatura)
    {
        RegistrarAviso(logger, banco, OrigemCartao, fatura.PagamentoFaturaAnterior);
        RegistrarAviso(logger, banco, OrigemCartao, fatura.VencimentoCicloCartoes);
    }

    private static void RegistrarRecusa(ILogger logger, Banco banco, string origem, RecusaOrigemDto recusa)
    {
        logger.LogWarning(
            "Recusa na sincronização: {Banco}, {Origem}, {Codigo}, {Descricao}",
            banco,
            origem,
            recusa.Codigo,
            recusa.Mensagem);
    }

    private static void RegistrarAviso(ILogger logger, Banco banco, string origem, Result conferencia)
    {
        if (conferencia.IsFailure)
            RegistrarAviso(logger, banco, origem, conferencia.Error);
    }

    private static void RegistrarAviso(ILogger logger, Banco banco, string origem, string descricao) =>
        logger.LogWarning("Aviso na sincronização: {Banco}, {Origem}, {Descricao}", banco, origem, descricao);
}
