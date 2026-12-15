using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Beneficiarios.Eventos;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Infrastructure.Persistence.Outbox;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using ControleFinanceiro.WebApi.Tests.Despesas.VincularTransacao;
using ControleFinanceiro.WebApi.Tests.Importacoes;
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
