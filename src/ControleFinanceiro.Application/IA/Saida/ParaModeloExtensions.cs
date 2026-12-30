using ControleFinanceiro.Application.Despesas;
using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Application.IA.Saida;

public static class ParaModeloExtensions
{
    extension(Transacao transacao)
    {
        public TransacaoParaModelo ParaModelo() => TransacaoParaModelo.De(transacao);
    }

    extension(Despesa despesa)
    {
        /// <inheritdoc cref="DespesaParaModelo.De(Despesa, MesReferencia)"/>
        public DespesaParaModelo ParaModelo(MesReferencia mes) => DespesaParaModelo.De(despesa, mes);

        /// <summary>Interno porque só quem achou o pagamento na própria despesa sabe que ele é dela.</summary>
        internal DespesaParaModelo ParaModelo(Pagamento pagamento) => DespesaParaModelo.De(despesa, pagamento);
    }

    extension(DespesaMes despesaMes)
    {
        public DespesaParaModelo ParaModelo() => DespesaParaModelo.De(despesaMes);

        /// <inheritdoc cref="DespesaPendenteParaModelo.De"/>
        public DespesaPendenteParaModelo ParaModelo(Beneficiario beneficiario, bool aConferir) =>
            DespesaPendenteParaModelo.De(despesaMes, beneficiario, aConferir);
    }

    extension(DespesaRecorrente recorrente)
    {
        public DespesaFixaParaModelo ParaModelo(DespesaMes despesaMes) => DespesaFixaParaModelo.De(recorrente, despesaMes);
    }

    extension(Beneficiario beneficiario)
    {
        public BeneficiarioParaModelo ParaModelo() => BeneficiarioParaModelo.De(beneficiario);
    }

    extension(Cartao cartao)
    {
        public CartaoParaModelo ParaModelo() => CartaoParaModelo.De(cartao);
    }

    extension(CandidatoPagamentoFaturaDto candidatoDto)
    {
        public CandidatoPagamentoFaturaParaModelo ParaModelo() => CandidatoPagamentoFaturaParaModelo.De(candidatoDto);
    }

    extension(BalancoMensal balanco)
    {
        public BalancoMensalParaModelo ParaModelo() => BalancoMensalParaModelo.De(balanco);
    }
}
