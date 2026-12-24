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
    /// <param name="Falha">Só quando a autorização da conexão expirou, e então as contas e os cartões dela não foram lidos.</param>
    /// <param name="Avisos">Do consentimento e da atualização da conexão, na ordem; vazio quando não há.</param>
    /// <param name="Contas">As contas da conexão, na ordem da fonte.</param>
    /// <param name="Cartoes">Os cartões da conexão, na ordem da fonte.</param>
    public sealed record class Conexao(
        string Banco,
        int Situacao,
        string? Falha,
        IReadOnlyList<string> Avisos,
        IReadOnlyList<Conta> Contas,
        IReadOnlyList<Cartao> Cartoes);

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

    /// <param name="Banco">O código COMPE do banco.</param>
    /// <param name="SufixoPrincipal">O final do cartão principal, quando a fonte o diz.</param>
    /// <param name="Faturas">Só quando as faturas do cartão foram lidas.</param>
    /// <param name="Recusa">Só quando a leitura do cartão falhou, e nada foi gravado nele.</param>
    public sealed record class Cartao(string Banco, string? SufixoPrincipal, FaturasCartao? Faturas, Recusa? Recusa);

    /// <param name="Periodo">O período em que as faturas fechadas foram lidas.</param>
    /// <param name="JaImportadas">Quantas faturas lidas já tinham sido importadas, e não foram regravadas.</param>
    /// <param name="Novas">As faturas lidas ainda não importadas, em ordem de vencimento.</param>
    /// <param name="Avisos">
    /// Um por fatura importada, nova ou antiga, que não soma o total que o banco cobrou, em ordem de vencimento; vazio
    /// quando todas fecham.
    /// </param>
    public sealed record class FaturasCartao(Periodo Periodo, int JaImportadas, IReadOnlyList<Fatura> Novas, IReadOnlyList<string> Avisos);

    /// <param name="Importacao">Só quando a fatura foi gravada.</param>
    /// <param name="Recusa">Só quando nada foi gravado da fatura.</param>
    public sealed record class Fatura(DateOnly Vencimento, ImportacaoFatura? Importacao, Recusa? Recusa);

    /// <param name="Cartoes">Um por cartão da fatura, na ordem em que os finais aparecem nela.</param>
    /// <param name="BeneficiariosSemAlias">Quantos textos de beneficiário distintos da fatura ainda não são alias.</param>
    /// <param name="AvisoPagamentoFaturaAnterior">Só quando a fatura não traz o pagamento da anterior.</param>
    /// <param name="AvisoVencimentoCicloCartoes">Só quando o vencimento não fecha com o ciclo cadastrado de algum cartão.</param>
    public sealed record class ImportacaoFatura(
        IReadOnlyList<CartaoImportado> Cartoes,
        int BeneficiariosSemAlias,
        string? AvisoPagamentoFaturaAnterior,
        string? AvisoVencimentoCicloCartoes);

    /// <param name="Sufixo">O final do cartão.</param>
    /// <param name="Lidas">Quantas transações do cartão a fatura trouxe.</param>
    /// <param name="Novas">Quantas delas foram gravadas.</param>
    /// <param name="JaExistentes">Quantas já tinham sido importadas, e foram puladas.</param>
    /// <param name="DespesasParceladasCriadas">Quantas despesas de compras parceladas a importação criou.</param>
    /// <param name="DespesasAdiadasCriadas">Quantas despesas adiadas do cartão a importação criou.</param>
    public sealed record class CartaoImportado(
        Guid IdImportacao,
        Guid IdCartao,
        string Sufixo,
        int Lidas,
        int Novas,
        int JaExistentes,
        int DespesasParceladasCriadas,
        int DespesasAdiadasCriadas);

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
            conexao.Contas.Select(Ler).ToArray(),
            conexao.Cartoes.Select(Ler).ToArray());
    }

    private static Conta Ler(ContaSincronizadaDto conta)
    {
        ContaOpenFinance origem = conta.Conta;

        return conta.Importacao.TryGetValue(out ExtratoImportadoDto? importado, out RecusaOrigemDto? recusa)
            ? new Conta(origem.Banco, origem.TipoConta, origem.SufixoConta.ToString(), Ler(importado), Recusa: null)
            : new Conta(origem.Banco, origem.TipoConta, origem.SufixoConta.ToString(), Importacao: null, Ler(recusa));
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

    private static Cartao Ler(CartaoSincronizadoDto cartao)
    {
        CartaoOpenFinance origem = cartao.Cartao;
        string? sufixoPrincipal = origem.SufixoPrincipal?.ToString();

        return cartao.Leitura.TryGetValue(out FaturasCartaoDto? faturas, out RecusaOrigemDto? recusa)
            ? new Cartao(origem.Banco, sufixoPrincipal, Ler(faturas), Recusa: null)
            : new Cartao(origem.Banco, sufixoPrincipal, Faturas: null, Ler(recusa));
    }

    private static FaturasCartao Ler(FaturasCartaoDto faturas)
    {
        return new FaturasCartao(
            Ler(faturas.Periodo),
            faturas.JaImportadas,
            faturas.Novas.Select(Ler).ToArray(),
            faturas.DiferencasTotal.Select(diferenca => diferenca.Aviso).ToArray());
    }

    private static Fatura Ler(FaturaSincronizadaDto fatura)
    {
        return fatura.Importacao.TryGetValue(out FaturaImportadaDto? importada, out RecusaOrigemDto? recusa)
            ? new Fatura(fatura.Vencimento, Ler(importada), Recusa: null)
            : new Fatura(fatura.Vencimento, Importacao: null, Ler(recusa));
    }

    private static ImportacaoFatura Ler(FaturaImportadaDto importada)
    {
        return new ImportacaoFatura(
            importada.Cartoes
                .Select(cartao => new CartaoImportado(
                    cartao.IdImportacao.Value,
                    cartao.IdCartao.Value,
                    cartao.Sufixo.ToString(),
                    cartao.Lidas,
                    cartao.Novas,
                    cartao.JaExistentes,
                    cartao.DespesasParceladasCriadas,
                    cartao.DespesasAdiadasCriadas))
                .ToArray(),
            importada.BeneficiariosSemAlias,
            importada.PagamentoFaturaAnterior.IsFailure ? importada.PagamentoFaturaAnterior.Error : null,
            importada.VencimentoCicloCartoes.IsFailure ? importada.VencimentoCicloCartoes.Error : null);
    }

    private static Recusa Ler(RecusaOrigemDto recusa) => new(recusa.Codigo, recusa.Mensagem);

    private static Periodo Ler(Domain.Shared.ValueObjects.Periodo periodo) => new(periodo.Inicio, periodo.Fim);
}
