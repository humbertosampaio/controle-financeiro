using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Importacoes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ControleFinanceiro.Infrastructure.Persistence.Importacoes;

internal sealed class ImportacaoFaturaConfiguration : IEntityTypeConfiguration<ImportacaoFatura>
{
    public void Configure(EntityTypeBuilder<ImportacaoFatura> entity)
    {
        entity.Property(i => i.IdCartao)
            .HasColumnName("id_cartao");

        entity.HasOne<Cartao>()
            .WithMany()
            .HasForeignKey(i => i.IdCartao)
            .OnDelete(DeleteBehavior.NoAction);

        entity.Property(i => i.Vencimento)
            .HasColumnName("data_vencimento_fatura")
            .HasConversion(vencimento => vencimento.Value, data => (VencimentoFatura)data);

        entity.OwnsMany(i => i.PagamentosAnteriores, pagamentos =>
        {
            pagamentos.ToTable("pagamentos_fatura_anterior", tabela =>
            {
                tabela.HasCheckConstraint("CK_pagamentos_fatura_anterior_sufixo", "sufixo ~ '^[0-9]{4}$'");
                tabela.HasCheckConstraint("CK_pagamentos_fatura_anterior_valor", "valor >= 0");
            });

            pagamentos.WithOwner()
                .HasForeignKey("id_importacao");

            pagamentos.Property<int>("id");
            pagamentos.HasKey("id");

            pagamentos.Property(p => p.Data)
                .HasColumnName("data");

            pagamentos.Property(p => p.Valor)
                .HasColumnName("valor");

            pagamentos.Property(p => p.Descricao)
                .HasColumnName("descricao");

            pagamentos.Property(p => p.Sufixo)
                .HasColumnName("sufixo")
                .HasConversion(sufixo => sufixo.Value, valor => (SufixoCartao)valor)
                .HasMaxLength(SufixoCartao.QuantidadeDigitos);
        });

        entity.Navigation(i => i.PagamentosAnteriores)
            .HasField("_pagamentosAnteriores")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
