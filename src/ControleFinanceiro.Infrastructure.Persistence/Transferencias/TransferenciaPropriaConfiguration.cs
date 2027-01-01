using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ControleFinanceiro.Infrastructure.Persistence.Transferencias;

internal sealed class TransferenciaPropriaConfiguration : IEntityTypeConfiguration<TransferenciaPropria>
{
    /// <summary>O filtro dos índices únicos da saída e da entrada: a desfeita libera as transações dela.</summary>
    private const string FiltroVigentes = "NOT desfeita";

    public void Configure(EntityTypeBuilder<TransferenciaPropria> entity)
    {
        entity.ToTable("transferencias_proprias", tabela =>
            tabela.HasCheckConstraint("CK_transferencias_proprias_saida_entrada", "id_transacao_saida <> id_transacao_entrada"));

        entity.HasKey(t => t.Id);

        entity.Property(t => t.Id)
            .HasColumnName("id");

        entity.Property(t => t.IdUsuario)
            .HasColumnName("id_usuario");

        entity.Property(t => t.IdSaida)
            .HasColumnName("id_transacao_saida");

        entity.Property(t => t.IdEntrada)
            .HasColumnName("id_transacao_entrada");

        entity.Property(t => t.FoiDesfeita)
            .HasColumnName("desfeita");

        entity.HasOne<Usuario>()
            .WithMany()
            .HasForeignKey(t => t.IdUsuario)
            .OnDelete(DeleteBehavior.Cascade);

        // Cascata, exceção entre agregados: apagar uma das transações apaga a transferência. Ela é raiz, e não parte da
        // Transacao, porque liga duas, e nenhuma delas muda quando ela é registrada ou desfeita.
        entity.HasOne<TransacaoConta>()
            .WithMany()
            .HasForeignKey(t => t.IdSaida)
            .OnDelete(DeleteBehavior.Cascade);

        entity.HasOne<TransacaoConta>()
            .WithMany()
            .HasForeignKey(t => t.IdEntrada)
            .OnDelete(DeleteBehavior.Cascade);

        // A rede da TransferenciasProprias para duas gravações ao mesmo tempo: uma transferência vigente por transação e
        // uma linha por par, vigente ou desfeita.
        entity.HasIndex(t => t.IdSaida)
            .IsUnique()
            .HasFilter(FiltroVigentes);

        entity.HasIndex(t => t.IdEntrada)
            .IsUnique()
            .HasFilter(FiltroVigentes);

        entity.HasIndex(t => new { t.IdSaida, t.IdEntrada })
            .HasDatabaseName("IX_transferencias_proprias_par")
            .IsUnique();
    }
}
