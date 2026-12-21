using ControleFinanceiro.Application.Importacoes;
using ControleFinanceiro.Application.OpenFinance;
using ControleFinanceiro.Domain.Importacoes;

namespace ControleFinanceiro.WebApi.Endpoints.Importacoes.Sincronizar;

/// <summary>O relato da sincronização com o Open Finance. Nada do conteúdo dos lançamentos entra nele.</summary>
/// <param name="Conexoes">As conexões configuradas, na ordem da fonte.</param>
public sealed record class SincronizarResponse(IReadOnlyList<SincronizarResponse.Conexao> Conexoes)
{
    /// <param name="Banco">O código COMPE do banco.</param>
    /// <param name="Situacao">O código da situação da conexão na última atualização da fonte.</param>
    /// <param name="Falha">Só quando a autorização da conexão expirou, e então as contas dela não foram lidas.</param>
    /// <param name="Avisos">Do consentimento e da atualização da conexão, na ordem; vazio quando não há.</param>
    /// <param name="Contas">As contas da conexão, na ordem da fonte.</param>
    public sealed record class Conexao(string Banco, int Situacao, string? Falha, IReadOnlyList<string> Avisos, IReadOnlyList<Conta> Contas);

    /// <param name="Banco">O código COMPE do banco.</param>
    /// <param name="Tipo">O código do tipo da conta.</param>
    /// <param name="Importacao">Só quando a conta foi gravada.</param>
    /// <param name="Recusa">Só quando nada foi gravado na conta.</param>
    public sealed record class Conta(string Banco, int Tipo, string Sufixo, Importacao? Importacao, Recusa? Recusa);

    /// <param name="ContaCriada">Se a conta não existia e foi criada pela sincronização.</param>
    /// <param name="BeneficiariosSemAlias">Quantos textos de beneficiário distintos do extrato ainda não são alias.</param>
    /// <param name="PeriodoNaoImportado">Os dias entre a importação anterior da conta e esta que nenhuma importação cobriu.</param>
    /// <param name="AvisoSomaPeriodo">Só quando a soma das transações gravadas no período não fecha com a do extrato.</param>
    public sealed record class Importacao(
        Guid IdImportacao,
        Guid IdConta,
        bool ContaCriada,
        Periodo Periodo,
        int Lidas,
        int Novas,
        int JaExistentes,
        int BeneficiariosSemAlias,
        Periodo? PeriodoNaoImportado,
        string? AvisoSomaPeriodo);

    /// <param name="Codigo">O identificador estável da recusa.</param>
    public sealed record class Recusa(string Codigo, string Mensagem);

    public sealed record class Periodo(DateOnly Inicio, DateOnly Fim);

    /// <summary>A resposta da sincronização, a partir do relato do app service.</summary>
    public static SincronizarResponse Ler(SincronizacaoDto sincronizacao)
    {
        return new SincronizarResponse(sincronizacao.Conexoes.Select(Ler).ToArray());
    }

    private static Conexao Ler(ConexaoSincronizadaDto conexao)
    {
        string[] avisos = new[] { conexao.Consentimento, conexao.Atualizacao }
            .Where(conferencia => conferencia.IsFailure)
            .Select(conferencia => conferencia.Error)
            .ToArray();

        return new Conexao(
            conexao.Conexao.Banco,
            conexao.Conexao.Situacao,
            conexao.Autorizacao.IsFailure ? conexao.Autorizacao.Error : null,
            avisos,
            conexao.Contas.Select(Ler).ToArray());
    }

    private static Conta Ler(ContaSincronizadaDto conta)
    {
        ContaOpenFinance origem = conta.Conta;

        return conta.Importacao.TryGetValue(out ExtratoImportadoDto? importado, out RecusaOrigemDto? recusa)
            ? new Conta(origem.Banco, origem.TipoConta, origem.SufixoConta.ToString(), Ler(importado), Recusa: null)
            : new Conta(origem.Banco, origem.TipoConta, origem.SufixoConta.ToString(), Importacao: null, new Recusa(recusa.Codigo, recusa.Mensagem));
    }

    private static Importacao Ler(ExtratoImportadoDto importado)
    {
        return new Importacao(
            importado.IdImportacao.Value,
            importado.IdConta.Value,
            importado.ContaCriada,
            Ler(importado.Periodo),
            importado.Lidas,
            importado.Novas,
            importado.JaExistentes,
            importado.BeneficiariosSemAlias,
            importado.PeriodoNaoImportado.TryGetValue(out Domain.Shared.ValueObjects.Periodo? naoImportado) ? Ler(naoImportado) : null,
            importado.SomaPeriodo.IsFailure ? importado.SomaPeriodo.Error : null);
    }

    private static Periodo Ler(Domain.Shared.ValueObjects.Periodo periodo) => new(periodo.Inicio, periodo.Fim);
}
