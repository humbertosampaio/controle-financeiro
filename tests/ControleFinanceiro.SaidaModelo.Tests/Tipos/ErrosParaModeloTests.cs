using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Application.OpenFinance;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Documentos;
using ControleFinanceiro.Tests.Shared.Empresas;
using ControleFinanceiro.Tests.Shared.PagamentosFatura;
using ControleFinanceiro.Tests.Shared.Respostas;
using ControleFinanceiro.Tests.Shared.Transacoes;
using ControleFinanceiro.Tests.Shared.Transferencias;
using CSharpFunctionalExtensions;
using System.Text.Json.Nodes;

namespace ControleFinanceiro.SaidaModelo.Tests.Tipos;

public sealed class ErrosParaModeloTests
{
    private const string MensagemFonte = "A fonte do Open Finance respondeu com um texto próprio.";

    public static readonly TheoryData<ErroParaModelo> Erros = new(
        ErrosParaModelo.Consulta.MesInvalido,
        ErrosParaModelo.Consulta.UsuarioNaoEncontrado,
        ErrosParaModelo.Consulta.TransacaoNaoEncontrada,
        ErrosParaModelo.Consulta.DespesaNaoEncontrada,
        ErrosParaModelo.Consulta.CartaoNaoEncontrado,
        ErrosParaModelo.Vinculo.TransacaoJaVinculada,
        ErrosParaModelo.Vinculo.TransacaoEmTransferenciaPropria,
        ErrosParaModelo.Vinculo.TransacaoPagouFatura,
        ErrosParaModelo.Vinculo.DespesaJaPaga,
        ErrosParaModelo.Vinculo.DespesaJaCobrada,
        ErrosParaModelo.Vinculo.TransacaoNaoEhSaida,
        ErrosParaModelo.Vinculo.OrigemIncompativel,
        ErrosParaModelo.Vinculo.FaturaIncompativel,
        ErrosParaModelo.Vinculo.ParcelaIncompativel,
        ErrosParaModelo.PagamentoFatura.TransacaoPagouOutraFatura,
        ErrosParaModelo.PagamentoFatura.FaturaPagaPorOutraSaida,
        ErrosParaModelo.PagamentoFatura.FaturaNaoImportada,
        ErrosParaModelo.Vinculo.VinculoDesfeito,
        ErrosParaModelo.Vinculo.ResumoDivergente,
        ErrosParaModelo.Vinculo.BeneficiarioNaoIdentificado,
        ErrosParaModelo.Vinculo.DespesaNaoAguardaVinculo,
        ErrosParaModelo.Vinculo.VinculoAmbiguo,
        ErrosParaModelo.Vinculo.SugestaoInvalida,
        ErrosParaModelo.PagamentoFatura.ResumoDivergente,
        ErrosParaModelo.Sincronizacao.PeriodoIncompleto,
        ErrosParaModelo.Sincronizacao.DataInvalida,
        ErrosParaModelo.Sincronizacao.PeriodoInvalido,
        ErrosParaModelo.Sincronizacao.PeriodoFuturo,
        ErrosParaModelo.Sincronizacao.Autenticacao,
        ErrosParaModelo.Sincronizacao.ConexaoExpirada,
        ErrosParaModelo.Sincronizacao.Indisponivel,
        ErrosParaModelo.Sincronizacao.RespostaInvalida);

    public static readonly TheoryData<Erro, ErroParaModelo> ErrosDoDominio = new()
    {
        { ErroDespesaJaPaga.Instancia, ErrosParaModelo.Vinculo.DespesaJaPaga },
        { ErroDespesaJaCobrada.Instancia, ErrosParaModelo.Vinculo.DespesaJaCobrada },
        { ErroTransacaoNaoEhSaida.Instancia, ErrosParaModelo.Vinculo.TransacaoNaoEhSaida },
        { ErroOrigemIncompativelComDespesa.Instancia, ErrosParaModelo.Vinculo.OrigemIncompativel },
        { ErroFaturaIncompativelComDespesa.Instancia, ErrosParaModelo.Vinculo.FaturaIncompativel },
        { ErroParcelaIncompativelComDespesa.Instancia, ErrosParaModelo.Vinculo.ParcelaIncompativel },
        { ErroVinculoDesfeito.Instancia, ErrosParaModelo.Vinculo.VinculoDesfeito },
        { ErroBeneficiarioNaoIdentificado.Instancia, ErrosParaModelo.Vinculo.BeneficiarioNaoIdentificado },
        { ErroDespesaNaoAguardaVinculo.Instancia, ErrosParaModelo.Vinculo.DespesaNaoAguardaVinculo },
        { ErroVinculoAmbiguo.Instancia, ErrosParaModelo.Vinculo.VinculoAmbiguo },
        { ErroTransacaoPagouOutraFatura.Instancia, ErrosParaModelo.PagamentoFatura.TransacaoPagouOutraFatura },
        { ErroFaturaPagaPorOutraSaida.Instancia, ErrosParaModelo.PagamentoFatura.FaturaPagaPorOutraSaida },
        { ErroFaturaNaoImportada.Instancia, ErrosParaModelo.PagamentoFatura.FaturaNaoImportada },
        { ErroPeriodoFuturo.Instancia, ErrosParaModelo.Sincronizacao.PeriodoFuturo },
    };

    public static readonly TheoryData<TipoFalhaOpenFinance, ErroParaModelo> FalhasListagemConexoes = new()
    {
        { TipoFalhaOpenFinance.Autenticacao, ErrosParaModelo.Sincronizacao.Autenticacao },
        { TipoFalhaOpenFinance.ConexaoExpirada, ErrosParaModelo.Sincronizacao.ConexaoExpirada },
        { TipoFalhaOpenFinance.Indisponivel, ErrosParaModelo.Sincronizacao.Indisponivel },
        { TipoFalhaOpenFinance.RespostaInvalida, ErrosParaModelo.Sincronizacao.RespostaInvalida },
    };

    [Theory, MemberData(nameof(Erros))]
    public void Serializar_Deve_TerSomenteAMensagem(ErroParaModelo erro)
    {
        JsonObject json = erro.Serializar();

        json.Select(campo => campo.Key).Should().Equal("mensagem");
        new ErroLido(json).Mensagem.Should().NotBeEmpty();
    }

    [Theory, MemberData(nameof(ErrosDoDominio))]
    public void De_Quando_ErroDoDominio_Deve_RetornarAMensagemFixa(Erro erro, ErroParaModelo esperado)
    {
        ErrosParaModelo.De(erro).Should().BeSameAs(esperado);
    }

    // O erro só nasce no serviço, com a despesa que já usa a transação, e ela não vai à mensagem.
    [Theory, UsuarioUnicoAutoData]
    public void De_Quando_TransacaoJaVinculada_Deve_RetornarAMensagemFixa(
        DespesaSimples despesa,
        DespesaSimples outra,
        TransacoesDeTeste transacoes,
        LancamentoConta lancamento)
    {
        Transacao transacao = transacoes.DaConta(lancamento.SemCategoria().ComoSaida());
        Erro erro = VinculoTransacaoService.Vincular(transacao, despesa, outra, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Error;

        ErrosParaModelo.De(erro).Should().BeSameAs(ErrosParaModelo.Vinculo.TransacaoJaVinculada);
    }

    // O erro só nasce no serviço, com o pagamento da fatura, e ele não vai à mensagem.
    [Theory, UsuarioUnicoAutoData]
    public void De_Quando_TransacaoPagouFatura_Deve_RetornarAMensagemFixa(
        DespesaSimples despesa,
        Cartao cartao,
        MesReferencia mesFatura,
        TransacoesDeTeste transacoes,
        LancamentoConta lancamento)
    {
        Transacao transacao = transacoes.DaConta(lancamento.SemCategoria().ComoSaida());
        Erro erro = VinculoTransacaoService
            .Vincular(
                transacao,
                despesa,
                despesaQueUsaATransacao: Maybe<Despesa>.None,
                cartao.MontarPagamentosFaturas(mesFatura, transacao.Id, transacao.Data),
                transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []),
                empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []),
                cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []),
                refazerVinculoDesfeito: false)
            .Error;

        ErrosParaModelo.De(erro).Should().BeSameAs(ErrosParaModelo.Vinculo.TransacaoPagouFatura);
    }

    // O erro só nasce no serviço, com a transferência que usa a transação, e ela não vai à mensagem.
    [Theory, TransferenciaAutoData]
    public void De_Quando_TransacaoEmTransferenciaPropria_Deve_RetornarAMensagemFixa(
        CenarioTransferencia cenario,
        LancamentoConta linha,
        DespesaSimples despesa)
    {
        TransferenciaPropria transferencia = cenario.Transferir(linha);
        Erro erro = VinculoTransacaoService
            .Vincular(
                cenario.ObterTransacao(transferencia.IdSaida),
                despesa,
                despesaQueUsaATransacao: Maybe<Despesa>.None,
                new PagamentosFaturas(despesa.IdUsuario, pagamentos: []),
                cenario.Transferencias,
                empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []),
                cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []),
                refazerVinculoDesfeito: false)
            .Error;

        ErrosParaModelo.De(erro).Should().BeSameAs(ErrosParaModelo.Vinculo.TransacaoEmTransferenciaPropria);
    }

    // O erro só nasce no serviço, com a empresa que recebeu o aporte, e só a razão social dela vai à mensagem.
    [Theory, EmpresaAutoData]
    public void De_Quando_TransacaoEhAporte_Deve_LevarApenasARazaoSocialDaEmpresa(
        Empresa empresa,
        TransacoesDeTeste transacoes,
        LancamentoConta linha,
        DespesaSimples despesa)
    {
        Erro erro = VinculoTransacaoService
            .Vincular(
                transacoes.DaConta(empresa.MontarLinhaComCnpj(linha).ComoSaida()),
                despesa,
                despesaQueUsaATransacao: Maybe<Despesa>.None,
                new PagamentosFaturas(despesa.IdUsuario, pagamentos: []),
                transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []),
                empresa.MontarEmpresasUsuario(),
                cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []),
                refazerVinculoDesfeito: false)
            .Error;

        string mensagem = ErrosParaModelo.De(erro).Mensagem;

        mensagem.Should().Be($"A transação é um aporte na empresa \"{empresa.RazaoSocial}\", do próprio usuário, que não é despesa nem pagamento de fatura, e nada foi gravado: se ela não for um aporte, o usuário precisa corrigir o CNPJ ou os aliases dessa empresa antes.");
    }

    [Theory]
    [InlineDomainAutoData(FormaDocumento.CpfPuro)]
    [InlineDomainAutoData(FormaDocumento.CnpjComPontuacao)]
    public void TransacaoEhAporte_Quando_RazaoSocialComDocumento_Deve_SairComODocumentoMascarado(
        FormaDocumento forma,
        DocumentosDeTeste documentos)
    {
        TextoObrigatorio razaoSocial = (TextoObrigatorio)$"FULANO FICTICIO {documentos.Em(forma)}";

        string mensagem = ErrosParaModelo.Vinculo.TransacaoEhAporte(razaoSocial).Mensagem;

        mensagem.Should().Contain($"\"FULANO FICTICIO {documentos.Mascarado(forma)}\"").And.NotContain(documentos.Em(forma));
    }

    [Theory, MemberData(nameof(FalhasListagemConexoes))]
    public void De_Quando_ListagemConexoesFalhou_Deve_RetornarAMensagemFixaSemAMensagemDaFonte(TipoFalhaOpenFinance tipo, ErroParaModelo esperado)
    {
        FalhaOpenFinance falhaFonte = new(tipo, MensagemFonte);

        ErroParaModelo erro = ErrosParaModelo.De(FalhaSincronizacao.De(falhaFonte));

        erro.Should().BeSameAs(esperado);
        erro.Mensagem.Should().NotContain(MensagemFonte);
    }

    [Fact]
    public void De_Quando_PeriodoRecusado_Deve_RetornarAMensagemFixa()
    {
        ErroParaModelo erro = ErrosParaModelo.De(FalhaSincronizacao.De(ErroPeriodoFuturo.Instancia));

        erro.Should().BeSameAs(ErrosParaModelo.Sincronizacao.PeriodoFuturo);
    }

    [Fact]
    public void De_Quando_ErroSemMensagemMapeada_Deve_LancarExcecao()
    {
        Erro semMensagem = ErroTransacaoNaoCobrouADespesa.Instancia;

        Action act = () => ErrosParaModelo.De(semMensagem);

        act.Should().ThrowExactly<InvalidOperationException>().WithMessage($"*{semMensagem.Codigo}*{semMensagem.Descricao}*");
    }
}
