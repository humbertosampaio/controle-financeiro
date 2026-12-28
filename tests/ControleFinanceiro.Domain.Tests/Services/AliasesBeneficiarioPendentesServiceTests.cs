using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class AliasesBeneficiarioPendentesServiceTests
{
    [Theory, DomainAutoData]
    public void Listar_Quando_SaidasNaConta_Deve_TrazerAsContrapartesNaOrdemDosLancamentos(
        IdUsuario idUsuario,
        DateOnly data,
        ReaisPositivo valor,
        TextoObrigatorio descricao,
        IdentidadeLancamento identidade,
        string primeira,
        string segunda)
    {
        LancamentoConta[] lancamentos = [Saida(data, valor, descricao, primeira, identidade), Saida(data, valor, descricao, segunda, identidade)];

        IReadOnlyList<Alias> result = AliasesBeneficiarioPendentesService.Listar(idUsuario, beneficiariosDoUsuario: [], lancamentos);

        result.Select(a => a.TextoOriginal).Should().Equal(primeira, segunda);
    }

    [Theory, DomainAutoData]
    public void Listar_Quando_SaidasNoCartao_Deve_TrazerAsDescricoes(
        IdUsuario idUsuario,
        DateOnly data,
        ReaisPositivo valor,
        TextoObrigatorio estabelecimento,
        string contraparte,
        IdentidadeLancamento identidade)
    {
        IReadOnlyList<Alias> result = AliasesBeneficiarioPendentesService.Listar(
            idUsuario,
            beneficiariosDoUsuario: [],
            [LancamentoCartao.Criar(data, hora: null, -valor, estabelecimento, contraparte, parcela: null, categoriaBanco: null, identidade)]);

        result.Should().ContainSingle().Which.TextoOriginal.Should().Be(estabelecimento);
    }

    [Theory, DomainAutoData]
    public void Listar_Quando_TextoRepetidoComOutraGrafia_Deve_TrazerUmSoComOTextoDaPrimeiraVez(
        IdUsuario idUsuario,
        DateOnly data,
        ReaisPositivo valor,
        TextoObrigatorio descricao,
        IdentidadeLancamento identidade)
    {
        LancamentoConta[] lancamentos =
        [
            Saida(data, valor, descricao, "Padaria São João", identidade),
            Saida(data, valor, descricao, "PADARIA  SAO JOAO", identidade),
        ];

        IReadOnlyList<Alias> result = AliasesBeneficiarioPendentesService.Listar(idUsuario, beneficiariosDoUsuario: [], lancamentos);

        result.Should().ContainSingle().Which.TextoOriginal.Should().Be("Padaria São João");
    }

    [Theory, DomainAutoData]
    public void Listar_Quando_TextoJaEAliasDeUmBeneficiario_Deve_DeixarDeFora(
        [Frozen] IdUsuario idUsuario,
        [Frozen] Alias alias,
        Beneficiario beneficiario,
        DateOnly data,
        ReaisPositivo valor,
        TextoObrigatorio descricao,
        IdentidadeLancamento identidade)
    {
        IReadOnlyList<Alias> result = AliasesBeneficiarioPendentesService.Listar(
            idUsuario,
            [beneficiario],
            [Saida(data, valor, descricao, alias.TextoOriginal, identidade)]);

        result.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void Listar_Quando_Entrada_Deve_DeixarDeFora(
        IdUsuario idUsuario,
        DateOnly data,
        ReaisPositivo valor,
        TextoObrigatorio descricao,
        string contraparte,
        IdentidadeLancamento identidade)
    {
        LancamentoConta entrada = LancamentoConta.Criar(data, hora: null, valor, descricao, contraparte, categoriaBanco: null, identidade);

        IReadOnlyList<Alias> result = AliasesBeneficiarioPendentesService.Listar(idUsuario, beneficiariosDoUsuario: [], [entrada]);

        result.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void Listar_Quando_SaidaNaContaSemContraparte_Deve_DeixarDeFora(
        IdUsuario idUsuario,
        DateOnly data,
        ReaisPositivo valor,
        TextoObrigatorio descricao,
        IdentidadeLancamento identidade)
    {
        LancamentoConta boleto = LancamentoConta.Criar(data, hora: null, -valor, descricao, contraparte: null, categoriaBanco: null, identidade);

        IReadOnlyList<Alias> result = AliasesBeneficiarioPendentesService.Listar(idUsuario, beneficiariosDoUsuario: [], [boleto]);

        result.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void Listar_Quando_BeneficiarioDeOutroUsuario_Deve_LancarArgumentException(
        IdUsuario idUsuario,
        Beneficiario deOutroUsuario,
        LancamentoConta lancamento)
    {
        Action listar = () => AliasesBeneficiarioPendentesService.Listar(idUsuario, [deOutroUsuario], [lancamento]);

        listar.Should().ThrowExactly<ArgumentException>().WithParameterName("beneficiariosDoUsuario");
    }

    [Theory, DomainAutoData]
    public void ListarPendencias_Quando_DuasSaidasComOMesmoTexto_Deve_ContarEDarADataMaisRecente(
        [Frozen] IdUsuario idUsuario,
        TransacoesDeTeste transacoes,
        LancamentoConta linha,
        LancamentoConta outraLinha,
        TextoObrigatorio descricao,
        string contraparte)
    {
        TransacaoConta saida = transacoes.SaidaDaConta(linha, descricao, contraparte);
        TransacaoConta outraSaida = transacoes.SaidaDaConta(outraLinha, descricao, contraparte.ToLowerInvariant());

        IReadOnlyList<PendenciaBeneficiario> result = AliasesBeneficiarioPendentesService.ListarPendencias(idUsuario, beneficiariosDoUsuario: [], [saida, outraSaida], SemTransferencias(idUsuario), SemEmpresas(idUsuario));

        PendenciaBeneficiario pendencia = result.Should().ContainSingle().Subject;
        pendencia.Texto.Should().Be((Alias)contraparte);
        pendencia.QuantidadeTransacoes.Should().Be(2);
        pendencia.DataMaisRecente.Should().Be(new[] { saida.Data, outraSaida.Data }.Max());
    }

    [Theory, DomainAutoData]
    public void ListarPendencias_Quando_SaidasDasDuasOrigens_Deve_TrazerOsDoisTextos(
        [Frozen] IdUsuario idUsuario,
        Cartao cartao,
        TransacoesDeTeste transacoes,
        LancamentoConta linha,
        LancamentoConta outraLinha,
        TextoObrigatorio descricao,
        string contraparte)
    {
        TransacaoConta daConta = transacoes.SaidaDaConta(linha, descricao, contraparte);
        TransacaoCartao doCartao = transacoes.DoCartao(cartao, outraLinha.SemCategoria().ComoSaida());

        IReadOnlyList<PendenciaBeneficiario> result = AliasesBeneficiarioPendentesService.ListarPendencias(idUsuario, beneficiariosDoUsuario: [], [daConta, doCartao], SemTransferencias(idUsuario), SemEmpresas(idUsuario));

        result.Select(p => p.Texto).Should().BeEquivalentTo([daConta.AliasTextoBeneficiario, doCartao.AliasTextoBeneficiario]);
    }

    [Theory, DomainAutoData]
    public void ListarPendencias_Quando_TextoJaEhAlias_Deve_DeixarDeFora(
        [Frozen] IdUsuario idUsuario,
        TransacoesDeTeste transacoes,
        LancamentoConta linha,
        TextoObrigatorio descricao,
        string contraparte)
    {
        TransacaoConta saida = transacoes.SaidaDaConta(linha, descricao, contraparte);
        IReadOnlyList<Beneficiario> beneficiarios = BeneficiariosResolvidos.Dos(idUsuario, [linha.ComTextos(descricao, contraparte).ComoSaida()]);

        AliasesBeneficiarioPendentesService.ListarPendencias(idUsuario, beneficiarios, [saida], SemTransferencias(idUsuario), SemEmpresas(idUsuario)).Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void ListarPendencias_Quando_Entrada_Deve_DeixarDeFora([Frozen] IdUsuario idUsuario, TransacoesDeTeste transacoes, LancamentoConta linha)
    {
        TransacaoConta entrada = transacoes.DaConta(linha.SemCategoria().ComoEntrada());

        AliasesBeneficiarioPendentesService.ListarPendencias(idUsuario, beneficiariosDoUsuario: [], [entrada], SemTransferencias(idUsuario), SemEmpresas(idUsuario)).Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void ListarPendencias_Quando_BeneficiarioDeOutroUsuario_Deve_LancarExcecao(
        Beneficiario beneficiarioOutroUsuario,
        [Frozen] IdUsuario idUsuario,
        TransacoesDeTeste transacoes,
        LancamentoConta linha)
    {
        TransacaoConta saida = transacoes.DaConta(linha.SemCategoria().ComoSaida());

        Action listar = () => AliasesBeneficiarioPendentesService.ListarPendencias(idUsuario, [beneficiarioOutroUsuario], [saida], SemTransferencias(idUsuario), SemEmpresas(idUsuario));

        listar.Should().ThrowExactly<ArgumentException>().WithParameterName("beneficiariosDoUsuario");
    }

    [Theory, TransferenciaAutoData]
    public void ListarPendencias_Quando_SaidaEmTransferenciaPropria_Deve_ContarApenasAOutra(
        IdUsuario idUsuario,
        CenarioTransferencia cenario,
        TransacoesDeTeste transacoes,
        LancamentoConta linha,
        LancamentoConta outraLinha)
    {
        TransacaoConta saidaTransferencia = cenario.ObterTransacao(cenario.Transferir(linha).IdSaida);
        TransacaoConta outraSaida = transacoes.SaidaDaConta(outraLinha, outraLinha.Descricao, linha.Contraparte);

        IReadOnlyList<PendenciaBeneficiario> result = AliasesBeneficiarioPendentesService.ListarPendencias(
            idUsuario,
            beneficiariosDoUsuario: [],
            [saidaTransferencia, outraSaida],
            cenario.Transferencias,
            SemEmpresas(idUsuario));

        PendenciaBeneficiario pendencia = result.Should().ContainSingle().Subject;
        pendencia.Texto.Should().Be(saidaTransferencia.AliasTextoBeneficiario);
        pendencia.QuantidadeTransacoes.Should().Be(1);
    }

    [Theory, DomainAutoData]
    public void ListarPendencias_Quando_TransferenciasDeOutroUsuario_Deve_LancarExcecao(IdUsuario idUsuario, IdUsuario idOutroUsuario)
    {
        Action listar = () => AliasesBeneficiarioPendentesService.ListarPendencias(
            idUsuario,
            beneficiariosDoUsuario: [],
            transacoes: [],
            SemTransferencias(idOutroUsuario),
            SemEmpresas(idUsuario));

        listar.Should().ThrowExactly<ArgumentException>().WithParameterName("transferenciasProprias");
    }

    // A compra no cartão com o mesmo texto nunca é da empresa e continua na fila.
    [Theory, EmpresaAutoData]
    public void ListarPendencias_Quando_AporteECompraComOTextoDaEmpresa_Deve_ContarApenasACompra(
        IdUsuario idUsuario,
        Empresa empresa,
        Cartao cartao,
        TransacoesDeTeste transacoes,
        LancamentoConta linha)
    {
        TextoObrigatorio textoEmpresa = (TextoObrigatorio)empresa.Aliases[0].TextoOriginal;
        LancamentoConta linhaEmpresa = linha.SemCategoria().ComTextos(textoEmpresa, contraparte: textoEmpresa).ComoSaida();
        TransacaoConta aporte = transacoes.DaConta(linhaEmpresa);
        TransacaoCartao compra = transacoes.DoCartao(cartao, linhaEmpresa);

        IReadOnlyList<PendenciaBeneficiario> result = AliasesBeneficiarioPendentesService.ListarPendencias(
            idUsuario,
            beneficiariosDoUsuario: [],
            [aporte, compra],
            SemTransferencias(idUsuario),
            empresa.MontarEmpresasUsuario());

        PendenciaBeneficiario pendencia = result.Should().ContainSingle().Subject;
        pendencia.Texto.Should().Be(compra.AliasTextoBeneficiario);
        pendencia.QuantidadeTransacoes.Should().Be(1);
    }

    [Theory, DomainAutoData]
    public void ListarPendencias_Quando_EmpresasDeOutroUsuario_Deve_LancarExcecao(IdUsuario idUsuario, IdUsuario idOutroUsuario)
    {
        Action listar = () => AliasesBeneficiarioPendentesService.ListarPendencias(
            idUsuario,
            beneficiariosDoUsuario: [],
            transacoes: [],
            SemTransferencias(idUsuario),
            SemEmpresas(idOutroUsuario));

        listar.Should().ThrowExactly<ArgumentException>().WithParameterName("empresasUsuario");
    }

    private static TransferenciasProprias SemTransferencias(IdUsuario idUsuario) => new(idUsuario, transferencias: []);

    private static EmpresasUsuario SemEmpresas(IdUsuario idUsuario) => new(idUsuario, empresas: []);

    private static LancamentoConta Saida(DateOnly data, ReaisPositivo valor, TextoObrigatorio descricao, string contraparte, IdentidadeLancamento identidade)
    {
        return LancamentoConta.Criar(data, hora: null, -valor, descricao, contraparte, categoriaBanco: null, identidade);
    }
}
