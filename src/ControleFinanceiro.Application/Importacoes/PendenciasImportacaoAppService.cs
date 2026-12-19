using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.Importacoes;

/// <summary>
/// O que o usuário precisa resolver antes de importar um extrato ou uma fatura já lidos da fonte: os beneficiários e as
/// categorias do banco sem alias e, na fatura, os finais sem cartão. No extrato, diz também se a conta existe ou será
/// criada pela importação. Nada é gravado.
/// </summary>
public sealed class PendenciasImportacaoAppService
{
    private readonly IContaRepository _contaRepository;
    private readonly ICartaoRepository _cartaoRepository;
    private readonly IBeneficiarioRepository _beneficiarioRepository;
    private readonly ICategoriaDespesaRepository _categoriaDespesaRepository;

    public PendenciasImportacaoAppService(
        IContaRepository contaRepository,
        ICartaoRepository cartaoRepository,
        IBeneficiarioRepository beneficiarioRepository,
        ICategoriaDespesaRepository categoriaDespesaRepository)
    {
        _contaRepository = contaRepository;
        _cartaoRepository = cartaoRepository;
        _beneficiarioRepository = beneficiarioRepository;
        _categoriaDespesaRepository = categoriaDespesaRepository;
    }

    /// <returns>A conta e os beneficiários; falha com <see cref="ErroContaDeOutroTipo"/> quando a conta existe com outro tipo.</returns>
    public async Task<Result<PendenciasExtratoDto, Erro>> ListarDoExtratoAsync(IdUsuario idUsuario, Extrato extrato, CancellationToken ct)
    {
        IReadOnlyList<ContaBancaria> contas = await _contaRepository.ListarAsync(ct);
        IReadOnlyList<Beneficiario> beneficiarios = await _beneficiarioRepository.ListarAsync(ct);

        return ContaBancariaFactory
            .ObterDoFinal(idUsuario, contas, extrato.Banco, extrato.TipoConta, extrato.SufixoConta)
            .Map((Maybe<ContaBancaria> conta) => new PendenciasExtratoDto(conta, AliasesBeneficiarioPendentesService.Listar(idUsuario, beneficiarios, extrato.Lancamentos)));
    }

    public async Task<PendenciasFaturaDto> ListarDaFaturaAsync(IdUsuario idUsuario, Fatura fatura, CancellationToken ct)
    {
        IReadOnlyList<Cartao> cartoes = await _cartaoRepository.ListarAsync(ct);
        IReadOnlyList<Beneficiario> beneficiarios = await _beneficiarioRepository.ListarAsync(ct);
        IReadOnlyList<CategoriaDespesa> categorias = await _categoriaDespesaRepository.ListarAsync(ct);
        LancamentoCartao[] lancamentos = fatura.Lancamentos.Select(l => l.Lancamento).ToArray();

        return new PendenciasFaturaDto(
            fatura.Sufixos
                .Select(sufixo => new PendenciasFaturaDto.FinalCartao(sufixo, CartaoFactory.ObterDoFinal(idUsuario, cartoes, fatura.Banco, sufixo)))
                .ToArray(),
            AliasesBeneficiarioPendentesService.Listar(idUsuario, beneficiarios, lancamentos),
            AliasesCategoriaPendentesService.Listar(idUsuario, categorias, lancamentos));
    }
}
