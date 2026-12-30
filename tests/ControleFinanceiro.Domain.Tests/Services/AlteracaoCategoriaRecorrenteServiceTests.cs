using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Despesas.Eventos;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using SaidaDeTeste = ControleFinanceiro.Domain.Tests.Services.VinculoTransacaoServiceTests.SaidaDeTeste;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class AlteracaoCategoriaRecorrenteServiceTests
{
    [Theory, DomainAutoData]
    public void Alterar_Quando_OutraCategoriaDoUsuario_Deve_TrocarERegistrarOEvento(
        [Frozen] IdUsuario idUsuario,
        DespesaRecorrente recorrente,
        CategoriaDespesa categoria)
    {
        AlteracaoCategoriaRecorrenteService.Alterar(recorrente, categoria);

        recorrente.IdCategoria.Should().Be(categoria.Id);
        recorrente.Eventos
            .Where(evento => evento is not DespesaRecorrenteCadastradaEvent)
            .Should()
            .Equal(new CategoriaRecorrenteAlteradaEvent(idUsuario, recorrente.Id));
    }

    [Theory, DomainAutoData]
    public void Alterar_Quando_MesmaCategoria_Deve_RegistrarOutroEvento(
        [Frozen] IdUsuario idUsuario,
        DespesaRecorrente recorrente,
        CategoriaDespesa categoria)
    {
        AlteracaoCategoriaRecorrenteService.Alterar(recorrente, categoria);

        AlteracaoCategoriaRecorrenteService.Alterar(recorrente, categoria);

        CategoriaRecorrenteAlteradaEvent eventoCategoria = new(idUsuario, recorrente.Id);
        recorrente.Eventos
            .Where(evento => evento is not DespesaRecorrenteCadastradaEvent)
            .Should()
            .Equal(eventoCategoria, eventoCategoria);
    }

    [Theory, DomainAutoData]
    public void Alterar_Quando_CategoriaDeOutroUsuario_Deve_LancarExcecaoSemTrocar(
        DespesaRecorrente recorrente,
        CategoriaDespesa categoriaOutroUsuario)
    {
        IdCategoriaDespesa categoriaOriginal = recorrente.IdCategoria;

        Action act = () => AlteracaoCategoriaRecorrenteService.Alterar(recorrente, categoriaOutroUsuario);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("categoria");
        recorrente.IdCategoria.Should().Be(categoriaOriginal);
    }

    [Theory, CreditoAutoData]
    public void AplicarNasDespesas_Quando_NascidaDaRecorrenteECompraLigadaPaga_Deve_LevarACategoriaAsDuas(
        CenarioLigacaoRecorrente cenario,
        TransacoesDeTeste transacoes,
        SaidaDeTeste pagamento,
        CategoriaDespesa novaCategoria)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 0m);
        DespesaAdiada despesaPrevista = cenario.ComprarPrevista(recorrente);
        DespesaAdiada compraLigada = cenario.Comprar(100m);
        cenario.Ligar([recorrente], compraLigada).Should().Equal(compraLigada);
        cenario.PagarFatura(compraLigada, transacoes.DaConta(pagamento.AVista()));
        AlteracaoCategoriaRecorrenteService.Alterar(recorrente, novaCategoria);

        AlteracaoCategoriaRecorrenteService.AplicarNasDespesas(recorrente, [despesaPrevista, compraLigada]);

        despesaPrevista.IdCategoria.Should().Be(novaCategoria.Id);
        compraLigada.IdCategoria.Should().Be(novaCategoria.Id);
        compraLigada.Pagamento.FoiPagoPorTransacao.Should().BeTrue();
    }

    [Theory, CreditoAutoData]
    public void AplicarNasDespesas_Quando_DespesaDeOutraRecorrente_Deve_LancarExcecao(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 0m);
        DespesaAdiada despesaOutraRecorrente = cenario.ComprarPrevista(cenario.CriarRecorrente(valor: 100m, margem: 0m));

        Action act = () => AlteracaoCategoriaRecorrenteService.AplicarNasDespesas(recorrente, [despesaOutraRecorrente]);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("despesasGravadas");
    }
}
