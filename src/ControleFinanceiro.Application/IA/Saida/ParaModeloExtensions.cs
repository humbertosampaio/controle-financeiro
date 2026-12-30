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
        public DespesaParaModelo ParaModelo(MesReferencia mes) => DespesaParaModelo.De(despesa, mes);

        /// <inheritdoc cref="DespesaPendenteParaModelo.De"/>
        public DespesaPendenteParaModelo ParaModelo(Beneficiario beneficiario, MesReferencia mes, bool aConferir) =>
            DespesaPendenteParaModelo.De(despesa, beneficiario, mes, aConferir);

        /// <summary>Interno porque só quem achou o pagamento na própria despesa sabe que ele é dela.</summary>
        internal DespesaParaModelo ParaModelo(Pagamento pagamento) => DespesaParaModelo.De(despesa, pagamento);
    }

    extension(DespesaRecorrente recorrente)
    {
        public DespesaFixaParaModelo ParaModelo(DespesaMes despesaMes, MesReferencia mes) =>
            DespesaFixaParaModelo.De(recorrente, despesaMes, mes);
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
