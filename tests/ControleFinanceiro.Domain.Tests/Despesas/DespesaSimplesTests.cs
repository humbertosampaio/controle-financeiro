using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Despesas;
using ControleFinanceiro.Tests.Shared.Transacoes;
using CSharpFunctionalExtensions;
using SaidaDeTeste = ControleFinanceiro.Domain.Tests.Services.VinculoTransacaoServiceTests.SaidaDeTeste;

namespace ControleFinanceiro.Domain.Tests.Despesas;

public sealed class DespesaSimplesTests
{
    [Theory, DomainAutoData]
    public void Criar_Quando_ParametrosValidosEFormaPixOuBoleto_Deve_RetornarSucesso(
        IdUsuario idUsuario,
        MesReferencia mesReferencia,
        IdBeneficiario idBeneficiario,
        TextoObrigatorio descricao,
        IdCategoriaDespesa idCategoria,
        ReaisNaoNegativo valor)
    {
        DateOnly dataOcorrencia = mesReferencia.Inicio.AddDays(14);

        Result<DespesaSimples> result = DespesaSimples.Criar(
            idUsuario,
            idBeneficiario,
            descricao,
            idCategoria,
            dataOcorrencia,
            FormaPagamento.Pix,
            valor);

        DespesaSimples despesa = result.Should().Succeed().Which;
        despesa.IdUsuario.Should().Be(idUsuario);
        despesa.IdBeneficiario.Should().Be(idBeneficiario);
        despesa.Descricao.Should().Be(descricao);
        despesa.IdCategoria.Should().Be(idCategoria);
        despesa.DataOcorrencia.Should().Be(dataOcorrencia);
        despesa.FormaPagamento.Should().Be(FormaPagamento.Pix);
        despesa.MesReferencia.Should().Be(mesReferencia);

        Pagamento pagamento = despesa.Pagamento;
        pagamento.DataProjetada.Should().Be(dataOcorrencia);
        pagamento.DataEfetiva.Should().Be(dataOcorrencia);
        pagamento.Status.Should().Be(StatusPagamento.Pago);
        pagamento.ValorProjetado.Should().Be(valor);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_SemCategoria_Deve_RetornarSucessoSemCategoria(
        IdUsuario idUsuario,
        IdBeneficiario idBeneficiario,
        TextoObrigatorio descricao,
        DateOnly dataOcorrencia,
        ReaisNaoNegativo valor)
    {
        Result<DespesaSimples> result = DespesaSimples.Criar(
            idUsuario,
            idBeneficiario,
            descricao,
            idCategoria: null,
            dataOcorrencia,
            FormaPagamento.Pix,
            valor);

        result.Should().Succeed()
            .Which.IdCategoria.Should().BeNull();
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_FormaPagamentoCredito_Deve_RetornarFalha(
        IdUsuario idUsuario,
        MesReferencia mesReferencia,
        IdBeneficiario idBeneficiario,
        TextoObrigatorio descricao,
        IdCategoriaDespesa idCategoria,
        ReaisNaoNegativo valor)
    {
        DateOnly dataOcorrencia = mesReferencia.Inicio.AddDays(14);

        Result<DespesaSimples> result = DespesaSimples.Criar(
            idUsuario,
            idBeneficiario,
            descricao,
            idCategoria,
            dataOcorrencia,
            FormaPagamento.Credito,
            valor);

        result.Should().FailWith("Cartão de Crédito não é uma forma de pagamento válida para despesa simples");
    }

    [Theory]
    [InlineDomainAutoData(1)] // Pix
    [InlineDomainAutoData(3)] // Boleto
    public void Prever_Quando_FormaPixOuBoleto_Deve_RetornarDespesaPendenteNoDiaDaOcorrencia(
        int valorFormaPagamento,
        IdUsuario idUsuario,
        MesReferencia mesReferencia,
        IdBeneficiario idBeneficiario,
        TextoObrigatorio descricao,
        IdCategoriaDespesa idCategoria,
        ReaisNaoNegativo valor,
        IdDespesaRecorrente idDespesaRecorrente)
    {
        FormaPagamento formaPagamento = FormaPagamento.FromValue(valorFormaPagamento);
        DateOnly dataOcorrencia = mesReferencia.Inicio.AddDays(14);

        Result<DespesaSimples> result = DespesaSimples.Prever(
            idUsuario,
            idBeneficiario,
            descricao,
            idCategoria,
            dataOcorrencia,
            formaPagamento,
            valor,
            idDespesaRecorrente);

        DespesaSimples despesa = result.Should().Succeed().Which;
        despesa.Id.Should().Be(IdDespesa.DaRecorrente(idDespesaRecorrente, mesReferencia));
        despesa.IdUsuario.Should().Be(idUsuario);
        despesa.IdBeneficiario.Should().Be(idBeneficiario);
        despesa.Descricao.Should().Be(descricao);
        despesa.IdCategoria.Should().Be(idCategoria);
        despesa.DataOcorrencia.Should().Be(dataOcorrencia);
        despesa.FormaPagamento.Should().Be(formaPagamento);
        despesa.IdDespesaRecorrente.Should().Be(idDespesaRecorrente);
        despesa.MesReferencia.Should().Be(mesReferencia);

        Pagamento pagamento = despesa.Pagamento;
        pagamento.DataProjetada.Should().Be(dataOcorrencia);
        pagamento.DataEfetiva.Should().BeNull();
        pagamento.Status.Should().Be(StatusPagamento.Pendente);
        pagamento.ValorProjetado.Should().Be(valor);
    }

    [Theory, DomainAutoData]
    public void Prever_Quando_FormaPagamentoCredito_Deve_RetornarFalha(
        IdUsuario idUsuario,
        IdBeneficiario idBeneficiario,
        TextoObrigatorio descricao,
        IdCategoriaDespesa idCategoria,
        DateOnly dataOcorrencia,
        ReaisNaoNegativo valor,
        IdDespesaRecorrente idDespesaRecorrente)
    {
        Result<DespesaSimples> result = DespesaSimples.Prever(
            idUsuario,
            idBeneficiario,
            descricao,
            idCategoria,
            dataOcorrencia,
            FormaPagamento.Credito,
            valor,
            idDespesaRecorrente);

        result.Should().FailWith("Cartão de Crédito não é uma forma de pagamento válida para despesa simples");
    }

    [Theory, DomainAutoData]
    public void PagamentoDoMes_Quando_MesDaDespesa_Deve_RetornarOPagamento(DespesaSimples despesa)
    {
        Maybe<Pagamento> result = despesa.PagamentoDoMes(despesa.MesReferencia);

        result.Should().HaveValue(despesa.Pagamento);
    }

    [Theory, DomainAutoData]
    public void PagamentoDoMes_Quando_OutroMes_Deve_RetornarVazio(DespesaSimples despesa)
    {
        Maybe<Pagamento> result = despesa.PagamentoDoMes(despesa.MesReferencia.Posterior());

        result.Should().HaveNoValue();
    }

    [Theory, DomainAutoData]
    public void ValorVigenteDoMes_Quando_Pendente_Deve_RetornarOValorProjetado(DespesaSimples despesa)
    {
        Maybe<ReaisNaoNegativo> result = despesa.ValorVigenteDoMes(despesa.MesReferencia);

        result.Should().HaveValue(despesa.Pagamento.ValorProjetado);
    }

    [Theory, DomainAutoData]
    public void ValorVigenteDoMes_Quando_OutroMes_Deve_RetornarVazio(DespesaSimples despesa)
    {
        Maybe<ReaisNaoNegativo> result = despesa.ValorVigenteDoMes(despesa.MesReferencia.Posterior());

        result.Should().HaveNoValue();
    }

    [Theory, UsuarioUnicoAutoData]
    public void UsaTransacao_Quando_PagaPelaSaida_Deve_SerVerdadeiro(DespesaSimples sut, TransacoesDeTeste transacoes, SaidaDeTeste saida)
    {
        TransacaoConta saidaConta = Pagar(sut, transacoes, saida);

        sut.UsaTransacao(saidaConta.Id).Should().BeTrue();
    }

    [Theory, UsuarioUnicoAutoData]
    public void UsaTransacao_Quando_PagaPorOutraSaida_Deve_SerFalso(
        DespesaSimples sut,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida,
        IdTransacao outraTransacao)
    {
        Pagar(sut, transacoes, saida);

        sut.UsaTransacao(outraTransacao).Should().BeFalse();
    }

    [Theory, DomainAutoData]
    public void AguardaVinculo_Quando_PendenteNoMes_Deve_SerVerdadeiro(DespesaSimples sut)
    {
        sut.AguardaVinculo(sut.MesReferencia).Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public void AguardaVinculo_Quando_OutroMes_Deve_SerFalso(DespesaSimples sut)
    {
        sut.AguardaVinculo(sut.MesReferencia.Posterior()).Should().BeFalse();
    }

    [Theory, DomainAutoData]
    public void AguardaVinculo_Quando_MesmoMesDeOutroAno_Deve_SerFalso(DespesaSimples sut)
    {
        sut.AguardaVinculo(sut.MesReferencia.Anterior(meses: 12)).Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void AguardaVinculo_Quando_PagaPelaSaida_Deve_SerFalso(DespesaSimples sut, TransacoesDeTeste transacoes, SaidaDeTeste saida)
    {
        Pagar(sut, transacoes, saida);

        sut.AguardaVinculo(sut.MesReferencia).Should().BeFalse();
    }

    [Theory, DomainAutoData]
    public void PassaPelaConciliacao_Quando_NascidaDaRecorrente_Deve_SerVerdadeiro(DespesaSimples sut)
    {
        sut.PassaPelaConciliacao.Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public void PassaPelaConciliacao_Quando_SemRecorrente_Deve_SerFalso(DespesaSimples modelo)
    {
        DespesaSimples sut = modelo.SemRecorrente();

        sut.PassaPelaConciliacao.Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void TransacaoVinculoConfirmado_Quando_PagaPelaSaida_Deve_SerASaida(DespesaSimples sut, TransacoesDeTeste transacoes, SaidaDeTeste saida)
    {
        TransacaoConta saidaConta = Pagar(sut, transacoes, saida);

        sut.TransacaoVinculoConfirmado.Should().HaveValue(saidaConta.Id);
    }

    [Theory, DomainAutoData]
    public void TransacaoVinculoConfirmado_Quando_Pendente_Deve_SerVazia(DespesaSimples sut)
    {
        sut.TransacaoVinculoConfirmado.Should().HaveNoValue();
    }

    [Theory, UsuarioUnicoAutoData]
    public void TransacaoVinculoConfirmado_Quando_SemRecorrente_Deve_SerVazia(DespesaSimples modelo, TransacoesDeTeste transacoes, SaidaDeTeste saida)
    {
        DespesaSimples sut = modelo.SemRecorrente();
        Pagar(sut, transacoes, saida);

        sut.TransacaoVinculoConfirmado.Should().HaveNoValue();
    }

    [Theory, UsuarioUnicoAutoData]
    public void TemVinculoConfirmado_Quando_PagaPelaSaida_Deve_SerVerdadeiro(DespesaSimples sut, TransacoesDeTeste transacoes, SaidaDeTeste saida)
    {
        Pagar(sut, transacoes, saida);

        sut.TemVinculoConfirmado.Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public void TemVinculoConfirmado_Quando_Pendente_Deve_SerFalso(DespesaSimples sut)
    {
        sut.TemVinculoConfirmado.Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void VinculoFoiConfirmado_Quando_PagaPelaSaida_Deve_SerVerdadeiro(DespesaSimples sut, TransacoesDeTeste transacoes, SaidaDeTeste saida)
    {
        TransacaoConta saidaConta = Pagar(sut, transacoes, saida);

        sut.VinculoFoiConfirmado(saidaConta.Id).Should().BeTrue();
    }

    [Theory, UsuarioUnicoAutoData]
    public void VinculoFoiConfirmado_Quando_OutraTransacao_Deve_SerFalso(
        DespesaSimples sut,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida,
        IdTransacao outraTransacao)
    {
        Pagar(sut, transacoes, saida);

        sut.VinculoFoiConfirmado(outraTransacao).Should().BeFalse();
    }

    [Theory, DomainAutoData]
    public void TemPagamentoNoMes_Quando_MesDoPagamento_Deve_SerVerdadeiro(DespesaSimples sut)
    {
        sut.TemPagamentoNoMes(sut.MesReferencia).Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public void TemPagamentoNoMes_Quando_OutroMes_Deve_SerFalso(DespesaSimples sut)
    {
        sut.TemPagamentoNoMes(sut.MesReferencia.Posterior()).Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void UsaTransacaoSemVinculoConfirmado_Quando_PagaPelaSaida_Deve_SerFalso(DespesaSimples sut, TransacoesDeTeste transacoes, SaidaDeTeste saida)
    {
        TransacaoConta saidaConta = Pagar(sut, transacoes, saida);

        sut.UsaTransacaoSemVinculoConfirmado(saidaConta.Id).Should().BeFalse();
    }

    [Theory, DomainAutoData]
    public void UsaTransacaoSemVinculoConfirmado_Quando_NaoUsaATransacao_Deve_SerFalso(DespesaSimples sut, IdTransacao idTransacao)
    {
        sut.UsaTransacaoSemVinculoConfirmado(idTransacao).Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void UsaTransacaoSemVinculoConfirmado_Quando_SemRecorrentePagaPelaSaida_Deve_SerVerdadeiro(
        DespesaSimples modelo,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        DespesaSimples sut = modelo.SemRecorrente();
        TransacaoConta saidaConta = Pagar(sut, transacoes, saida);

        sut.UsaTransacaoSemVinculoConfirmado(saidaConta.Id).Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public void AguardaVinculoReaberto_Quando_PendenteNoMes_Deve_SerVerdadeiro(DespesaSimples sut)
    {
        sut.AguardaVinculoReaberto(sut.MesReferencia).Should().BeTrue();
    }

    [Theory, UsuarioUnicoAutoData]
    public void AguardaVinculoReaberto_Quando_PagaPelaSaida_Deve_SerVerdadeiro(DespesaSimples sut, TransacoesDeTeste transacoes, SaidaDeTeste saida)
    {
        Pagar(sut, transacoes, saida);

        sut.AguardaVinculoReaberto(sut.MesReferencia).Should().BeTrue();
    }

    [Theory, UsuarioUnicoAutoData]
    public void AguardaVinculoReaberto_Quando_PagaPelaSaidaEOutroMes_Deve_SerFalso(DespesaSimples sut, TransacoesDeTeste transacoes, SaidaDeTeste saida)
    {
        Pagar(sut, transacoes, saida);

        sut.AguardaVinculoReaberto(sut.MesReferencia.Posterior()).Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void AguardaVinculoReaberto_Quando_SemRecorrentePagaPelaSaida_Deve_SerFalso(
        DespesaSimples modelo,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        DespesaSimples sut = modelo.SemRecorrente();
        Pagar(sut, transacoes, saida);

        sut.AguardaVinculoReaberto(sut.MesReferencia).Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void ReabrirVinculo_Quando_PagaPelaSaida_Deve_VoltarAPendente(DespesaSimples sut, TransacoesDeTeste transacoes, SaidaDeTeste saida)
    {
        Pagamento pendente = sut.Pagamento;
        Pagar(sut, transacoes, saida);

        UnitResult<Erro> result = sut.ReabrirVinculo();

        result.Should().Succeed();
        sut.Pagamento.Should().Be(pendente);
        sut.TemVinculoConfirmado.Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void ReabrirVinculo_Deve_NaoRegistrarOVinculoDesfeito(DespesaSimples sut, TransacoesDeTeste transacoes, SaidaDeTeste saida)
    {
        Pagar(sut, transacoes, saida);

        sut.ReabrirVinculo().Should().Succeed();

        sut.VinculosDesfeitos.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void ReabrirVinculo_Quando_SemVinculoConfirmado_Deve_LancarExcecao(DespesaSimples sut)
    {
        Action act = () => sut.ReabrirVinculo();

        act.Should().ThrowExactly<InvalidOperationException>();
    }

    private static TransacaoConta Pagar(DespesaSimples despesa, TransacoesDeTeste transacoes, SaidaDeTeste saida)
    {
        TransacaoConta saidaConta = transacoes.DaConta(saida.AVista());
        VinculoTransacaoService.Vincular(saidaConta, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();
        return saidaConta;
    }
}
