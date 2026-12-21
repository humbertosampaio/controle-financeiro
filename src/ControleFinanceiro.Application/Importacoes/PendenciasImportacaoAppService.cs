using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.Importacoes;

/// <summary>
/// O que o usuário precisa resolver antes de importar uma fatura já lida da fonte: os beneficiários e as categorias do
/// banco sem alias. Diz também se o cartão de cada final da fatura existe ou será criado pela importação. Nada é gravado.
/// </summary>
public sealed class PendenciasImportacaoAppService
{
    private readonly ICartaoRepository _cartaoRepository;
    private readonly IBeneficiarioRepository _beneficiarioRepository;
    private readonly ICategoriaDespesaRepository _categoriaDespesaRepository;

    public PendenciasImportacaoAppService(
        ICartaoRepository cartaoRepository,
        IBeneficiarioRepository beneficiarioRepository,
        ICategoriaDespesaRepository categoriaDespesaRepository)
    {
        _cartaoRepository = cartaoRepository;
        _beneficiarioRepository = beneficiarioRepository;
        _categoriaDespesaRepository = categoriaDespesaRepository;
    }

    public async Task<PendenciasFaturaDto> ListarDaFaturaAsync(IdUsuario idUsuario, Fatura fatura, CancellationToken ct)
    {
        CartoesUsuario cartoes = await _cartaoRepository.ListarAsync(ct);
        IReadOnlyList<Beneficiario> beneficiarios = await _beneficiarioRepository.ListarAsync(ct);
        IReadOnlyList<CategoriaDespesa> categorias = await _categoriaDespesaRepository.ListarAsync(ct);
        LancamentoCartao[] lancamentos = fatura.Lancamentos.Select(l => l.Lancamento).ToArray();

        return new PendenciasFaturaDto(
            fatura.Sufixos
                .Select(sufixo => new PendenciasFaturaDto.FinalCartao(sufixo, cartoes.ObterDoFinal(fatura.Banco, sufixo)))
                .ToArray(),
            AliasesBeneficiarioPendentesService.Listar(idUsuario, beneficiarios, lancamentos),
            AliasesCategoriaPendentesService.Listar(idUsuario, categorias, lancamentos));
    }
}
