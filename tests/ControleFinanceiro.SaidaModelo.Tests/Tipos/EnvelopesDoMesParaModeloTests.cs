using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Despesas;
using ControleFinanceiro.Tests.Shared.Respostas;
using ControleFinanceiro.Tests.Shared.Transacoes;
using System.Text.Json.Nodes;

namespace ControleFinanceiro.SaidaModelo.Tests.Tipos;

/// <summary>Os envelopes que as ferramentas devolvem: o mês e os dados, ou só o erro.</summary>
public sealed class EnvelopesDoMesParaModeloTests
{
    [Theory, UsuarioUnicoAutoData]
    public void SerializarTransacoes_Deve_TerOMesEAsTransacoes(TransacoesDeTeste transacoes, LancamentoConta lancamento)
    {
        Transacao transacao = transacoes.DaConta(lancamento.SemCategoria());
        MesReferencia mes = transacao.Data;

        JsonObject json = TransacoesDoMesParaModelo.De(mes, [transacao.ParaModelo()]).Serializar();

        json.Select(campo => campo.Key).Should().BeEquivalentTo("mes", "transacoes");
        TransacoesDoMesLidas lidas = new(json);
        lidas.Mes.Should().Be(mes.ToString());
        lidas.Transacoes.Should().ContainSingle();
    }

    [Theory, DomainAutoData]
    public void SerializarDespesasFixas_Deve_TerOMesEAsDespesasFixas(MesReferencia mes, Fixture fixture)
    {
        fixture.Inject(FormaPagamento.Pix);
        DespesaRecorrente recorrente = fixture.Create<DespesaRecorrente>();

        JsonObject json = DespesasFixasDoMesParaModelo.De(mes, [recorrente.ParaModelo(recorrente.Prever(mes))]).Serializar();

        json.Select(campo => campo.Key).Should().BeEquivalentTo("mes", "despesasFixas");
        DespesasFixasDoMesLidas lidas = new(json);
        lidas.Mes.Should().Be(mes.ToString());
        lidas.DespesasFixas.Should().ContainSingle();
    }

    // Os nomes do JSON divergem das propriedades (TotalPago, TotalPendente, SaldoPrevisto): só o atributo os produz.
    [Theory, DomainAutoData]
    public void SerializarBalanco_Deve_TerOMesEOsTotais(Usuario usuario, MesReferencia mes)
    {
        BalancoMensal balanco = BalancoMensalService.Calcular(usuario, usuario.Id.MontarDespesasMes(mes));

        JsonObject json = balanco.ParaModelo().Serializar();

        json.Select(campo => campo.Key).Should().BeEquivalentTo("mes", "rendaLiquida", "pago", "pendente", "saldo");
        BalancoLido lido = new(json);
        lido.Mes.Should().Be(balanco.Mes.ToString());
        lido.RendaLiquida.Should().Be(balanco.RendaLiquida);
        lido.Pago.Should().Be(balanco.TotalPago);
        lido.Pendente.Should().Be(balanco.TotalPendente);
        lido.Saldo.Should().Be(balanco.SaldoPrevisto);
    }

    [Fact]
    public void SerializarTransacoes_Quando_Falha_Deve_TerSoOErro()
    {
        JsonObject json = TransacoesDoMesParaModelo.Falha(ErrosParaModelo.Consulta.MesInvalido).Serializar();

        json.Select(campo => campo.Key).Should().Equal("erro");
    }

    [Fact]
    public void SerializarDespesasFixas_Quando_Falha_Deve_TerSoOErro()
    {
        JsonObject json = DespesasFixasDoMesParaModelo.Falha(ErrosParaModelo.Consulta.MesInvalido).Serializar();

        json.Select(campo => campo.Key).Should().Equal("erro");
    }

    [Fact]
    public void SerializarBalanco_Quando_Falha_Deve_TerSoOErro()
    {
        JsonObject json = BalancoMensalParaModelo.Falha(ErrosParaModelo.Consulta.UsuarioNaoEncontrado).Serializar();

        json.Select(campo => campo.Key).Should().Equal("erro");
        ErroLido.DoEnvelope(json).Mensagem.Should().Be(ErrosParaModelo.Consulta.UsuarioNaoEncontrado.Mensagem);
    }
}
