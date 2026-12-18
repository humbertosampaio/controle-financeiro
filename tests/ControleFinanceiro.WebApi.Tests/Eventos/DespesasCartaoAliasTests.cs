using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Beneficiarios.Eventos;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Infrastructure.Persistence.Outbox;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Despesas.PagarFatura;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using ControleFinanceiro.WebApi.Tests.Despesas.PagarFatura;
using ControleFinanceiro.WebApi.Tests.Despesas.VincularTransacao;
using ControleFinanceiro.WebApi.Tests.Importacoes;
using ControleFinanceiro.WebApi.Tests.Importacoes.ImportarExtrato;
using ControleFinanceiro.WebApi.Tests.Importacoes.ImportarFatura;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;

namespace ControleFinanceiro.WebApi.Tests.Eventos;

/// <summary>
/// A fatura do C6 importada antes dos aliases dos beneficiários, e as despesas do cartão criadas quando o worker trata as
/// mensagens dos aliases cadastrados depois.
/// </summary>
[Collection(ApiCollection.Nome)]
public sealed class DespesasCartaoAliasTests : IAsyncLifetime
{
    /// <summary>As compras à vista da fatura, que ganham adiada, como na importação com os aliases já cadastrados.</summary>
    private const int QuantidadeAdiadas = 5;

    private readonly ApiComPostgresFixture _api;

    public DespesasCartaoAliasTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task ProcessarPendentes_Quando_AliasCadastradoDepoisDaImportacao_Deve_CriarAsDespesasECobrarAParcela(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await ImportarSemAliasesAsync(cadastro);
        await _api.ResolverBeneficiariosDaFaturaAsync(idUsuario, LayoutArquivoImportacao.C6CartaoCsv, FaturaCartaoC6.Completo());

        await _api.ProcessarPendentesAsync();

        (await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaAdiada>())).Should().HaveCount(QuantidadeAdiadas)
            .And.OnlyContain(d => d.Cobranca != null && !d.Pagamento.EstaPago);
        Transacao parcela = await _api.ObterTransacaoAsync(idUsuario, VinculoExtensions.CompraParcelada);
        ParcelaDespesa cobrada = (await _api.ObterParceladasAsync()).Single().Parcelas.Single(p => p.TemCobranca);
        cobrada.NumeroParcela.Should().Be(FaturaCartaoC6.NumeroParcelaCompraAntiga);
        cobrada.Cobranca.Should().Be(new Cobranca(parcela.Id, parcela.ValorAbsoluto));
    }

    [Theory, ApiAutoData]
    public async Task ProcessarPendentes_Quando_EventosDosAliasesTratadosDeNovo_Deve_NaoDuplicar(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await ImportarSemAliasesAsync(cadastro);
        await _api.ResolverBeneficiariosDaFaturaAsync(idUsuario, LayoutArquivoImportacao.C6CartaoCsv, FaturaCartaoC6.Completo());
        await _api.ProcessarPendentesAsync();
        List<Despesa> criadas = await _api.ObterTodosAsync(db => db.Despesas);

        await TratarDeNovoAsync();

        (await _api.ObterTodosAsync(db => db.Despesas)).Should().BeEquivalentTo(criadas);
    }

    // O alias novo não cria despesa, porque a compra já tem a dela, mas libera a parcela que esperava por ele.
    [Theory, ApiAutoData]
    public async Task ProcessarPendentes_Quando_AliasDoOutroTextoDaCompraCadastradoDepois_Deve_CobrarAParcelaSemCriarDespesa(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ImportarFaturaC6Async(idUsuario);
        await _api.ProcessarPendentesAsync();
        await _api.ImportarFaturaComSucessoAsync(idUsuario, LayoutArquivoImportacao.C6CartaoCsv, FaturaCartaoC6.ComParcelaSeguinteOutroTexto());
        await _api.ProcessarPendentesAsync();
        DespesaParcelada despesa = (await _api.ObterParceladasAsync()).Single();
        await _api.AtribuirAliasAsync(idUsuario, despesa.IdBeneficiario, FaturaCartaoC6.OutroTextoCompraAntiga);

        await _api.ProcessarPendentesAsync();

        (await _api.ObterParceladasAsync())
            .Should().ContainSingle()
            .Which.Parcelas
            .Where(p => p.TemCobranca)
            .Select(p => p.NumeroParcela)
            .Should().BeEquivalentTo([FaturaCartaoC6.NumeroParcelaCompraAntiga, FaturaCartaoC6.NumeroParcelaSeguinte]);
    }

    // Pagar a fatura antes exige alguma cobrança: todos os textos têm alias, menos o da compra à vista do final 1111.
    [Theory, ApiAutoData]
    public async Task ProcessarPendentes_Quando_FaturaJaPagaPorUmaSaida_Deve_PagarADespesaNovaPelaMesmaSaida(
        CadastrarUsuarioRequest cadastro,
        PagarFaturaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ImportarExtratoC6Async(idUsuario);
        LayoutArquivoImportacao layout = LayoutArquivoImportacao.C6CartaoCsv;
        await _api.ResolverCartoesDaFaturaAsync(idUsuario, layout, FaturaCartaoC6.Completo());
        await _api.ResolverCategoriasDaFaturaAsync(idUsuario, layout, FaturaCartaoC6.Completo());
        await _api.ResolverBeneficiariosDaFaturaAsync(idUsuario, layout, FaturaCartaoC6.Completo(), VinculoExtensions.CompraAVista);
        await _api.ImportarFaturaComSucessoAsync(idUsuario, layout, FaturaCartaoC6.Completo());
        await _api.ProcessarPendentesAsync();
        Transacao saida = await _api.ObterTransacaoAsync(idUsuario, VinculoExtensions.PixEnviado);
        Cartao fisico = (await _api.ObterTodosAsync(db => db.Cartoes)).Single(c => c.Sufixo == FaturaCartaoC6.SufixoFisico);
        await _api.PagarFaturaComSucessoAsync(idUsuario, requisicao.Pagando(saida, fisico.Id, FaturaCartaoC6.MesVencimento));
        await CadastrarAliasAsync(idUsuario, VinculoExtensions.CompraAVista);

        await _api.ProcessarPendentesAsync();

        Pagamento pagamento = (await _api.ObterAdiadaDaCompraAsync(idUsuario, VinculoExtensions.CompraAVista)).Pagamento;
        pagamento.Status.Should().Be(StatusPagamento.Pago);
        pagamento.IdTransacao.Should().Be(saida.Id);
        pagamento.DataEfetiva.Should().Be(saida.Data);
        pagamento.ValorEfetivo.Should().Be((ReaisPositivo)123.45m);
    }

    // Cada final da fatura é importado num arquivo e pago por uma saída: só quem liga sabe qual delas paga a compra nova.
    [Theory, ApiAutoData]
    public async Task ProcessarPendentes_Quando_FaturaPagaPorDuasSaidas_Deve_DeixarADespesaNovaPendente(
        CadastrarUsuarioRequest cadastro,
        PagarFaturaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ImportarExtratoC6Async(idUsuario);
        LayoutArquivoImportacao layout = LayoutArquivoImportacao.C6CartaoCsv;
        await _api.ResolverCartoesDaFaturaAsync(idUsuario, layout, FaturaCartaoC6.Completo());
        await _api.ResolverCategoriasDaFaturaAsync(idUsuario, layout, FaturaCartaoC6.Completo());
        await _api.ResolverBeneficiariosDaFaturaAsync(idUsuario, layout, FaturaCartaoC6.Completo(), VinculoExtensions.CompraAVista);
        List<Cartao> cartoes = await _api.ObterTodosAsync(db => db.Cartoes);
        Transacao pix = await _api.ObterTransacaoAsync(idUsuario, VinculoExtensions.PixEnviado);
        Transacao boleto = (await _api.ObterTodosAsync(db => db.Transacoes))
            .Single(t => t.EhSaida && t.Data == ExtratoContaC6.DiaBoleto && t.ValorAbsoluto == (ReaisPositivo)FaturaCartaoC6.TotalPagaPeloBoleto);
        await ImportarEPagarFinalAsync(idUsuario, cartoes.Single(c => c.Sufixo == FaturaCartaoC6.SufixoFisico), pix, requisicao);
        await ImportarEPagarFinalAsync(idUsuario, cartoes.Single(c => c.Sufixo == FaturaCartaoC6.SufixoVirtual), boleto, requisicao);
        await CadastrarAliasAsync(idUsuario, VinculoExtensions.CompraAVista);

        await _api.ProcessarPendentesAsync();

        (await _api.ObterAdiadaDaCompraAsync(idUsuario, VinculoExtensions.CompraAVista)).Pagamento.Status.Should().Be(StatusPagamento.Pendente);
    }

    /// <summary>A fatura do C6 importada com os cartões e as categorias cadastrados, mas sem nenhum beneficiário.</summary>
    private async Task<Guid> ImportarSemAliasesAsync(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        LayoutArquivoImportacao layout = LayoutArquivoImportacao.C6CartaoCsv;
        await _api.ResolverCartoesDaFaturaAsync(idUsuario, layout, FaturaCartaoC6.Completo());
        await _api.ResolverCategoriasDaFaturaAsync(idUsuario, layout, FaturaCartaoC6.Completo());
        await _api.ImportarFaturaComSucessoAsync(idUsuario, layout, FaturaCartaoC6.Completo());

        return idUsuario;
    }

    /// <summary>As linhas do final importadas num arquivo só delas, e a fatura paga pela saída.</summary>
    private async Task ImportarEPagarFinalAsync(Guid idUsuario, Cartao cartao, Transacao saida, PagarFaturaRequest requisicao)
    {
        await _api.ImportarFaturaComSucessoAsync(idUsuario, LayoutArquivoImportacao.C6CartaoCsv, FaturaCartaoC6.ApenasLinhasFinal(cartao.Sufixo));
        await _api.ProcessarPendentesAsync();
        await _api.PagarFaturaComSucessoAsync(idUsuario, requisicao.Pagando(saida, cartao.Id, FaturaCartaoC6.MesVencimento));
    }

    private async Task CadastrarAliasAsync(Guid idUsuario, string texto)
    {
        await _api.CadastrarBeneficiariosAsync(idUsuario, new CadastrarLoteBeneficiariosRequest
        {
            Itens = [new ItemBeneficiarioDto { Alias = texto, Nome = texto }],
        });
    }

    /// <summary>Entrega de novo ao tratador cada evento de alias gravado, como numa mensagem tratada duas vezes.</summary>
    private async Task TratarDeNovoAsync()
    {
        List<MensagemOutbox> mensagens = await _api.ObterTodosAsync(db => db.MensagensOutbox.Where(m => m.Tipo == "alias-beneficiario-adicionado"));
        foreach (MensagemOutbox mensagem in mensagens)
        {
            await using AsyncServiceScope escopo = _api.ServicosWorker.CreateAsyncScope();
            await escopo.ServiceProvider
                .GetRequiredService<IEventDispatcher>()
                .DispatchAsync(JsonSerializer.Deserialize<AliasBeneficiarioAdicionadoEvent>(mensagem.Conteudo)!, CancellationToken.None);
        }
    }
}
