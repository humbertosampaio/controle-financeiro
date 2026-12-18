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
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;

namespace ControleFinanceiro.WebApi.Tests.Eventos;

/// <summary>
/// A fatura importada antes dos aliases dos beneficiários, e as despesas do cartão criadas quando o worker trata as
/// mensagens dos aliases cadastrados depois.
/// </summary>
[Collection(ApiCollection.Nome)]
public sealed class DespesasCartaoAliasTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public DespesasCartaoAliasTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task ProcessarPendentes_Quando_AliasCadastradoDepoisDaImportacao_Deve_CriarAsDespesasECobrarAParcela(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ImportarFaturaSemBeneficiariosAsync(idUsuario, fatura);
        await _api.ResolverBeneficiariosFaturaAsync(idUsuario, fatura.Completa());

        await _api.ProcessarPendentesAsync();

        IReadOnlyList<DespesaAdiada> adiadas = await _api.ObterTodosAsync(db => db.Despesas.OfType<DespesaAdiada>());
        adiadas.Should()
            .HaveSameCount(fatura.ComprasAVista)
            .And.OnlyContain(d => d.Cobranca != null && !d.Pagamento.EstaPago);
        Transacao parcela = await _api.ObterTransacaoAsync(idUsuario, fatura.CompraParcelada);
        ParcelaDespesa cobrada = (await _api.ObterParceladasAsync()).Single().Parcelas.Single(p => p.TemCobranca);
        cobrada.NumeroParcela.Should().Be(fatura.Parcela.Numero);
        cobrada.Cobranca.Should().Be(new Cobranca(parcela.Id, parcela.ValorAbsoluto));
    }

    [Theory, ApiAutoData]
    public async Task ProcessarPendentes_Quando_EventosDosAliasesTratadosDeNovo_Deve_NaoDuplicar(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ImportarFaturaSemBeneficiariosAsync(idUsuario, fatura);
        await _api.ResolverBeneficiariosFaturaAsync(idUsuario, fatura.Completa());
        await _api.ProcessarPendentesAsync();
        List<Despesa> criadas = await _api.ObterTodosAsync(db => db.Despesas);

        await TratarDeNovoAsync();

        (await _api.ObterTodosAsync(db => db.Despesas)).Should().BeEquivalentTo(criadas);
    }

    // O alias novo não cria despesa, porque a compra já tem a dela, mas libera a parcela que esperava por ele.
    [Theory, ApiAutoData]
    public async Task ProcessarPendentes_Quando_AliasDoOutroTextoDaCompraCadastradoDepois_Deve_CobrarAParcelaSemCriarDespesa(
        CadastrarUsuarioRequest cadastro,
        FaturaDeTeste fatura,
        TextoObrigatorio outroTexto)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarFaturaAsync(idUsuario, fatura);
        await _api.ProcessarPendentesAsync();
        await _api.ImportarFaturaComSucessoAsync(idUsuario, fatura.ComParcelaSeguinte(outroTexto));
        await _api.ProcessarPendentesAsync();
        DespesaParcelada despesa = (await _api.ObterParceladasAsync()).Single();
        await _api.AtribuirAliasAsync(idUsuario, despesa.IdBeneficiario, outroTexto);

        await _api.ProcessarPendentesAsync();

        (await _api.ObterParceladasAsync())
            .Should().ContainSingle()
            .Which.Parcelas
            .Where(p => p.TemCobranca)
            .Select(p => p.NumeroParcela)
            .Should().BeEquivalentTo([fatura.Parcela.Numero, fatura.ParcelaSeguinte.Numero]);
    }

    // Pagar a fatura antes exige alguma cobrança: todos os textos têm alias, menos o de uma compra à vista do cartão físico.
    [Theory, ApiAutoData]
    public async Task ProcessarPendentes_Quando_FaturaJaPagaPorUmaSaida_Deve_PagarADespesaNovaPelaMesmaSaida(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        PagarFaturaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarExtratoAsync(idUsuario, extrato);
        Fatura completa = fatura.Completa();
        await _api.ResolverCartoesFaturaAsync(idUsuario, completa);
        await _api.ResolverCategoriasFaturaAsync(idUsuario, completa);
        await _api.ResolverBeneficiariosFaturaAsync(idUsuario, completa, fatura.CompraAVista);
        await _api.ImportarFaturaComSucessoAsync(idUsuario, completa);
        await _api.ProcessarPendentesAsync();
        Transacao saida = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);
        Cartao fisico = (await _api.ObterTodosAsync(db => db.Cartoes)).Single(c => c.Sufixo == fatura.SufixoFisico);
        await _api.PagarFaturaComSucessoAsync(idUsuario, requisicao.Pagando(saida, fisico.Id, fatura.MesVencimento));
        await CadastrarAliasAsync(idUsuario, fatura.CompraAVista);

        await _api.ProcessarPendentesAsync();

        Pagamento pagamento = (await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista)).Pagamento;
        pagamento.Status.Should().Be(StatusPagamento.Pago);
        pagamento.IdTransacao.Should().Be(saida.Id);
        pagamento.DataEfetiva.Should().Be(saida.Data);
        pagamento.ValorEfetivo.Should().Be(fatura.CompraAVista.ValorAbsoluto);
    }

    // Cada final da fatura é importado à parte e pago por uma saída: só quem liga sabe qual delas paga a compra nova.
    [Theory, ApiAutoData]
    public async Task ProcessarPendentes_Quando_FaturaPagaPorDuasSaidas_Deve_DeixarADespesaNovaPendente(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        PagarFaturaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResolverEImportarExtratoAsync(idUsuario, extrato);
        Fatura completa = fatura.Completa();
        await _api.ResolverCartoesFaturaAsync(idUsuario, completa);
        await _api.ResolverCategoriasFaturaAsync(idUsuario, completa);
        await _api.ResolverBeneficiariosFaturaAsync(idUsuario, completa, fatura.CompraAVista);
        List<Cartao> cartoes = await _api.ObterTodosAsync(db => db.Cartoes);
        Transacao saida = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);
        Transacao outraSaida = await _api.ObterTransacaoAsync(idUsuario, extrato.OutraSaida);
        await ImportarEPagarFinalAsync(idUsuario, fatura, cartoes.Single(c => c.Sufixo == fatura.SufixoFisico), saida, requisicao);
        await ImportarEPagarFinalAsync(idUsuario, fatura, cartoes.Single(c => c.Sufixo == fatura.SufixoVirtual), outraSaida, requisicao);
        await CadastrarAliasAsync(idUsuario, fatura.CompraAVista);

        await _api.ProcessarPendentesAsync();

        (await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista)).Pagamento.Status.Should().Be(StatusPagamento.Pendente);
    }

    /// <summary>Os lançamentos do final importados à parte, e a fatura paga pela saída.</summary>
    private async Task ImportarEPagarFinalAsync(Guid idUsuario, FaturaDeTeste fatura, Cartao cartao, Transacao saida, PagarFaturaRequest requisicao)
    {
        await _api.ImportarFaturaComSucessoAsync(idUsuario, fatura.ApenasLancamentosFinal(cartao.Sufixo));
        await _api.ProcessarPendentesAsync();
        await _api.PagarFaturaComSucessoAsync(idUsuario, requisicao.Pagando(saida, cartao.Id, fatura.MesVencimento));
    }

    private async Task CadastrarAliasAsync(Guid idUsuario, LancamentoCartao compra)
    {
        string texto = compra.Descricao;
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
