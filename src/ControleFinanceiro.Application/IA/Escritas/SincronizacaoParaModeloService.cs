using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Application.OpenFinance;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.IA.Escritas;

/// <summary>
/// A sincronização com o Open Finance que o modelo pede, já como tipo de saída, numa chamada só, aprovada pelo usuário
/// no cliente. Lê o período pelo <see cref="PeriodoSincronizacaoInformado"/> e sincroniza o usuário atual pelo
/// <see cref="SincronizacaoOpenFinanceAppService"/>, que grava cada conta e cada fatura no seu commit.
/// </summary>
public sealed class SincronizacaoParaModeloService
{
    private readonly SincronizacaoOpenFinanceAppService _sincronizacaoOpenFinanceAppService;
    private readonly IUsuarioRepository _usuarios;
    private readonly IUsuarioAtual _usuarioAtual;

    public SincronizacaoParaModeloService(
        SincronizacaoOpenFinanceAppService sincronizacaoOpenFinanceAppService,
        IUsuarioRepository usuarios,
        IUsuarioAtual usuarioAtual)
    {
        _sincronizacaoOpenFinanceAppService = sincronizacaoOpenFinanceAppService;
        _usuarios = usuarios;
        _usuarioAtual = usuarioAtual;
    }

    /// <param name="inicio">Vem do modelo, no formato AAAA-MM-DD; vazio, junto com o fim, para o período padrão.</param>
    /// <param name="fim">Vem do modelo, no formato AAAA-MM-DD; vazio, junto com o início, para o período padrão.</param>
    public async Task<SincronizacaoParaModelo> SincronizarAsync(string inicio, string fim, CancellationToken cancellationToken)
    {
        Result<Maybe<Periodo>, ErroParaModelo> periodoEscolhido = PeriodoSincronizacaoInformado.Ler(inicio, fim);
        if (periodoEscolhido.IsFailure)
            return SincronizacaoParaModelo.Falha(periodoEscolhido.Error);

        Maybe<Usuario> usuario = await _usuarios.ObterPorIdAsync(_usuarioAtual.Id, cancellationToken);
        if (usuario.HasNoValue)
            return SincronizacaoParaModelo.Falha(ErrosParaModelo.Consulta.UsuarioNaoEncontrado);

        return await _sincronizacaoOpenFinanceAppService
            .SincronizarAsync(usuario.Value.Id, periodoEscolhido.Value, cancellationToken)
            .Match(SincronizacaoParaModelo.De, falha => SincronizacaoParaModelo.Falha(ErrosParaModelo.De(falha)));
    }
}
