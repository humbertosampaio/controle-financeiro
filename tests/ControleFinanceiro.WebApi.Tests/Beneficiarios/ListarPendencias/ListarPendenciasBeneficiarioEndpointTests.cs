using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.ListarPendencias;
using ControleFinanceiro.WebApi.Endpoints.Despesas.PagarFatura;
using ControleFinanceiro.WebApi.Endpoints.Empresas.Cadastrar;
using ControleFinanceiro.WebApi.Endpoints.Importacoes.Sincronizar;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.AutoFixture;
using ControleFinanceiro.WebApi.Tests.Despesas.PagarFatura;
using ControleFinanceiro.WebApi.Tests.Despesas.VincularTransacao;
using ControleFinanceiro.WebApi.Tests.Empresas;
using ControleFinanceiro.WebApi.Tests.Importacoes;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using ControleFinanceiro.WebApi.Tests.Transferencias;
using System.Net;
using System.Net.Http.Json;

namespace ControleFinanceiro.WebApi.Tests.Beneficiarios.ListarPendencias;

[Collection(ApiCollection.Nome)]
public sealed class ListarPendenciasBeneficiarioEndpointTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public ListarPendenciasBeneficiarioEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Get_Quando_FaturaImportadaSemAliases_Deve_ListarCadaTextoComAsSaidas(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        SincronizarResponse.ImportacaoFatura importada = await _api.ImportarFaturaSemBeneficiariosAsync(idUsuario, fatura);

        ListarPendenciasBeneficiarioResponse corpo = await ListarComSucessoAsync(idUsuario);

        // As seis saídas da fatura, em cinco textos; o pagamento da fatura anterior e o estorno são entradas.
        corpo.Pendencias.Should().BeEquivalentTo([
            Pendencia(fatura.CompraAVista, quantidadeTransacoes: 1),
            Pendencia(fatura.OutraCompraAVista, quantidadeTransacoes: 1),
            Pendencia(fatura.CompraAVistaVirtual, quantidadeTransacoes: 1),
            Pendencia(fatura.CompraRepetida, quantidadeTransacoes: 2),
            Pendencia(fatura.CompraParcelada, quantidadeTransacoes: 1),
        ]);
        corpo.Pendencias.Should().BeInDescendingOrder(p => p.DataMaisRecente);
        importada.BeneficiariosSemAlias.Should().Be(corpo.Pendencias.Count);
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_AliasCadastradoComOTextoDaFila_Deve_TirarOTextoDaFila(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ImportarFaturaSemBeneficiariosAsync(idUsuario, fatura);
        IReadOnlyList<ListarPendenciasBeneficiarioResponse.Pendencia> antes = (await ListarComSucessoAsync(idUsuario)).Pendencias;
        string texto = antes[0].Texto;
        await _api.CadastrarBeneficiariosAsync(idUsuario, new CadastrarLoteBeneficiariosRequest
        {
            Itens = [new ItemBeneficiarioDto { Alias = texto, Nome = texto }],
        });

        ListarPendenciasBeneficiarioResponse corpo = await ListarComSucessoAsync(idUsuario);

        corpo.Pendencias.Should().BeEquivalentTo(antes.Skip(1));
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_SaidaEmTransferenciaPropria_Deve_TirarOTextoDaFilaAteDesfazer(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste origem,
        ExtratoDeTeste destino)
    {
        TransferenciaPropria transferencia = await _api.CadastrarETransferirAsync(cadastro, origem, destino);
        Guid idUsuario = transferencia.IdUsuario.Value;
        TransacaoConta saida = await _api.ObterTransacaoContaAsync(transferencia.IdSaida);
        string textoSaida = saida.AliasTextoBeneficiario!.TextoNormalizado;

        ListarPendenciasBeneficiarioResponse respostaTransferenciaVigente = await ListarComSucessoAsync(idUsuario);
        await _api.DesfazerTransferenciaComSucessoAsync(transferencia);
        ListarPendenciasBeneficiarioResponse respostaTransferenciaDesfeita = await ListarComSucessoAsync(idUsuario);

        respostaTransferenciaVigente.Pendencias.Should().NotContain(p => p.Texto == textoSaida);
        respostaTransferenciaDesfeita.Pendencias.Should().ContainSingle(p => p.Texto == textoSaida);
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_EmpresaDoAporteCadastrada_Deve_TirarOTextoDaFila(
        CadastrarUsuarioRequest cadastro,
        CadastrarEmpresaRequest empresa,
        ExtratoDeTeste extrato)
    {
        LancamentoConta linha = empresa.MontarLinhaComCnpj(extrato.Saida, extrato.Saida.Data);
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResponderConexaoAsync(extrato.ComSaida(linha));
        await _api.SincronizarComSucessoAsync(idUsuario);
        Transacao aporte = await _api.ObterTransacaoAsync(idUsuario, linha);
        string textoAporte = aporte.AliasTextoBeneficiario!.TextoNormalizado;

        ListarPendenciasBeneficiarioResponse respostaSemEmpresa = await ListarComSucessoAsync(idUsuario);
        await _api.CadastrarEmpresaAsync(idUsuario, empresa);
        ListarPendenciasBeneficiarioResponse respostaComEmpresa = await ListarComSucessoAsync(idUsuario);

        respostaSemEmpresa.Pendencias.Should().ContainSingle(p => p.Texto == textoAporte);
        respostaComEmpresa.Pendencias.Should().NotContain(p => p.Texto == textoAporte);
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_SaidaPagouFatura_Deve_ManterOTextoNaFila(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        PagarFaturaRequest requisicao)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResponderConexaoAsync(extrato);
        await _api.SincronizarComSucessoAsync(idUsuario);
        await _api.ImportarFaturaSemBeneficiariosAsync(idUsuario, fatura);
        Cartao fisico = (await _api.ObterTodosAsync(db => db.Cartoes)).Single(c => c.Sufixo == fatura.SufixoFisico);
        Transacao saida = await _api.ObterTransacaoAsync(idUsuario, extrato.Saida);
        await _api.PagarFaturaComSucessoAsync(idUsuario, requisicao.Pagando(saida, fisico.Id, fatura.MesVencimento));

        ListarPendenciasBeneficiarioResponse corpo = await ListarComSucessoAsync(idUsuario);

        corpo.Pendencias.Should().ContainSingle(p => p.Texto == saida.AliasTextoBeneficiario!.TextoNormalizado);
    }

    [Fact]
    public async Task Get_Quando_IdUsuarioVazio_Deve_RetornarErroNoIdUsuario()
    {
        using HttpResponseMessage resposta = await ListarAsync(Guid.Empty);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().Equal("idUsuario");
    }

    private static ListarPendenciasBeneficiarioResponse.Pendencia Pendencia(LancamentoCartao compra, int quantidadeTransacoes) =>
        new(compra.AliasTextoBeneficiario!.TextoNormalizado, quantidadeTransacoes, compra.Data);

    private async Task<ListarPendenciasBeneficiarioResponse> ListarComSucessoAsync(Guid idUsuario)
    {
        using HttpResponseMessage resposta = await ListarAsync(idUsuario);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        return (await resposta.Content.ReadFromJsonAsync<ListarPendenciasBeneficiarioResponse>())!;
    }

    private Task<HttpResponseMessage> ListarAsync(Guid idUsuario) =>
        _api.CriarCliente(idUsuario).GetAsync(new Uri($"/api/usuarios/{idUsuario}/beneficiarios/pendencias", UriKind.Relative));
}
