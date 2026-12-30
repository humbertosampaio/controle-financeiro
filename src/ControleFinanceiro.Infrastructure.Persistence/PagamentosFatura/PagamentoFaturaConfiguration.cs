using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ControleFinanceiro.Infrastructure.Persistence.PagamentosFatura;

internal sealed class PagamentoFaturaConfiguration : IEntityTypeConfiguration<PagamentoFatura>
{
    private const string ColunaIdPagamentoFatura = "id_pagamento_fatura";

    public void Configure(EntityTypeBuilder<PagamentoFatura> entity)
    {
        entity.ToTable("pagamentos_fatura");

        entity.HasKey(p => p.Id);

        entity.Property(p => p.Id)
            .HasColumnName("id");

        entity.Property(p => p.IdUsuario)
            .HasColumnName("id_usuario");

        entity.Property(p => p.IdSaida)
            .HasColumnName("id_transacao_saida");

        entity.Property(p => p.Data)
            .HasColumnName("data");

        entity.HasOne<Usuario>()
            .WithMany()
            .HasForeignKey(p => p.IdUsuario)
            .OnDelete(DeleteBehavior.Cascade);

        // NoAction, e não Restrict: no Postgres, o Restrict confere na hora e quebraria a exclusão em cascata do usuário,
        // que apaga as transações e os pagamentos no mesmo comando.
        entity.HasOne<TransacaoConta>()
            .WithMany()
            .HasForeignKey(p => p.IdSaida)
            .OnDelete(DeleteBehavior.NoAction);

        // Este índice e o dos cartões são a rede da PagamentosFaturas para duas gravações ao mesmo tempo: uma fatura por
        // saída e uma saída por cartão em cada mês.
        entity.HasIndex(p => p.IdSaida)
            .IsUnique();

        entity.OwnsMany(p => p.Cartoes, cartoes =>
        {
            cartoes.ToTable("cartoes_fatura_paga");

            cartoes.WithOwner()
                .HasForeignKey(ColunaIdPagamentoFatura);

            cartoes.Property(c => c.IdCartao)
                .HasColumnName("id_cartao");

            cartoes.Property(c => c.MesVencimento)
                .HasColumnName("mes_vencimento");

            cartoes.HasKey(ColunaIdPagamentoFatura, nameof(CartaoFaturaPaga.IdCartao));

            // A migration PagamentosFatura adia esta FK para o commit, que o EF não configura: sem isso, a exclusão em
            // cascata do usuário falharia.
            cartoes.HasOne<Cartao>()
                .WithMany()
                .HasForeignKey(c => c.IdCartao)
                .OnDelete(DeleteBehavior.NoAction);

            cartoes.HasIndex(c => new { c.IdCartao, c.MesVencimento })
                .IsUnique();
        });

        entity.Navigation(p => p.Cartoes)
            .HasField("_cartoes")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
