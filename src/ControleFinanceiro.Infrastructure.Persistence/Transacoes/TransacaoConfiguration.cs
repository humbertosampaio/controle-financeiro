using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ControleFinanceiro.Infrastructure.Persistence.Transacoes;

/// <summary>
/// Uma tabela para toda a hierarquia (TPH), com o tipo na coluna <c>tipo</c>.
/// </summary>
internal sealed class TransacaoConfiguration : IEntityTypeConfiguration<Transacao>
{
    internal const string TipoConta = "conta";
    internal const string TipoCartao = "cartao";

    internal const string ColunaOperacaoInvestimento = "operacao_investimento";
    private const string ColunaContraparteTitularidade = "contraparte_titularidade";
    private const string ColunaContraparteIspb = "contraparte_ispb";

    public void Configure(EntityTypeBuilder<Transacao> entity)
    {
        // Os CHECK repetem no esquema o que o domínio já garante; a API é a única porta de entrada dos dados.
        entity.ToTable("transacoes", tabela =>
        {
            tabela.HasCheckConstraint(
                "CK_transacoes_origem",
                $"(tipo = '{TipoConta}' AND id_conta IS NOT NULL AND id_cartao IS NULL) OR (tipo = '{TipoCartao}' AND id_cartao IS NOT NULL AND id_conta IS NULL)");
            tabela.HasCheckConstraint("CK_transacoes_chave_deduplicacao", "chave_deduplicacao ~ '^[0-9a-f]{64}$'");
            // O num_nulls = 0 na segunda parte não é redundante: a CHECK passa quando a expressão dá NULL, e uma parcela
            // com só uma das colunas preenchida daria NULL sem ele.
            tabela.HasCheckConstraint(
                "CK_transacoes_parcela",
                $"num_nulls(parcela_numero, parcela_total) = 2 OR (num_nulls(parcela_numero, parcela_total) = 0 AND parcela_total >= 2 AND parcela_numero BETWEEN 1 AND parcela_total AND tipo = '{TipoCartao}')");
            tabela.HasCheckConstraint("CK_transacoes_mes_vencimento_fatura", $"(tipo = '{TipoCartao}') = (mes_vencimento_fatura IS NOT NULL)");
            tabela.HasCheckConstraint("CK_transacoes_operacao_investimento", $"(tipo = '{TipoConta}') = ({ColunaOperacaoInvestimento} IS NOT NULL)");
            // Só a conta informa a titularidade da contraparte, e o banco dela só vem com a mesma titularidade.
            tabela.HasCheckConstraint(
                "CK_transacoes_contraparte_titularidade",
                $"tipo = '{TipoConta}' OR {ColunaContraparteTitularidade} = {Titularidade.NaoInformada.Value}");
            tabela.HasCheckConstraint(
                "CK_transacoes_contraparte_ispb",
                $"{ColunaContraparteIspb} IS NULL OR ({ColunaContraparteTitularidade} = {Titularidade.Mesma.Value} AND {ColunaContraparteIspb} ~ '^[0-9]{{{Ispb.QuantidadeDigitos}}}$')");
            tabela.HasCheckConstraint("CK_transacoes_alias_texto_beneficiario", "btrim(alias_texto_beneficiario) <> ''");
            // Só a saída tem alias, e a saída cujo texto tem letra ou dígito o tem preenchido. O texto feito só de símbolos
            // fica de fora: repetir aqui a normalização inteira do TextoNormalizado não compensa.
            tabela.HasCheckConstraint(
                "CK_transacoes_alias_texto_beneficiario_saida",
                $"(valor < 0 OR alias_texto_beneficiario IS NULL) AND (valor >= 0 OR alias_texto_beneficiario IS NOT NULL OR coalesce(CASE tipo WHEN '{TipoConta}' THEN contraparte ELSE descricao END, '') !~ '[[:alnum:]]')");
        });

        entity.HasDiscriminator<string>("tipo")
            .HasValue<TransacaoConta>(TipoConta)
            .HasValue<TransacaoCartao>(TipoCartao);

        entity.HasKey(t => t.Id);

        entity.Property(t => t.Id)
            .HasColumnName("id");

        entity.Property(t => t.IdUsuario)
            .HasColumnName("id_usuario");

        entity.HasOne<Usuario>()
            .WithMany()
            .HasForeignKey(t => t.IdUsuario)
            .OnDelete(DeleteBehavior.Cascade);

        entity.Property(t => t.IdImportacao)
            .HasColumnName("id_importacao");

        // NoAction, e não Restrict: a FK só é conferida no fim do comando, quando a exclusão do usuário, em cascata, já
        // apagou as importações e as transações.
        entity.HasOne<Importacao>()
            .WithMany()
            .HasForeignKey(t => t.IdImportacao)
            .OnDelete(DeleteBehavior.NoAction);

        entity.Property(t => t.Data)
            .HasColumnName("data");

        entity.Property(t => t.Hora)
            .HasColumnName("hora");

        entity.Property(t => t.Valor)
            .HasColumnName("valor");

        entity.Property(t => t.Descricao)
            .HasColumnName("descricao");

        entity.ComplexProperty(t => t.Contraparte, contraparte =>
        {
            contraparte.Property(c => c.Texto)
                .HasColumnName("contraparte");

            contraparte.Property(c => c.Titularidade)
                .HasColumnName(ColunaContraparteTitularidade);

            contraparte.Property(c => c.Ispb)
                .HasColumnName(ColunaContraparteIspb)
                .HasConversion(ispb => ispb!.Value, valor => (Ispb)valor)
                .HasMaxLength(Ispb.QuantidadeDigitos)
                .IsFixedLength();
        });

        entity.Property(t => t.CategoriaBanco)
            .HasColumnName("categoria_banco");

        // Lido do banco, o TextoOriginal vem igual ao normalizado; a igualdade do Alias é pelo normalizado.
        entity.Property(t => t.AliasTextoBeneficiario)
            .HasColumnName("alias_texto_beneficiario")
            .HasConversion(alias => alias!.TextoNormalizado, valor => (Alias)valor);

        entity.HasIndex(t => new { t.IdUsuario, t.AliasTextoBeneficiario });

        entity.Property(t => t.Chave)
            .HasColumnName("chave_deduplicacao")
            .HasConversion(chave => chave.Value, valor => (ChaveDeduplicacao)valor)
            .HasMaxLength(ChaveDeduplicacao.QuantidadeCaracteres)
            .IsFixedLength();

        entity.HasIndex(t => t.Chave)
            .IsUnique();
    }
}
