using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ControleFinanceiro.Infrastructure.Persistence.Empresas;

internal sealed class EmpresaConfiguration : IEntityTypeConfiguration<Empresa>
{
    private const string ColunaIdEmpresa = "id_empresa";

    public void Configure(EntityTypeBuilder<Empresa> entity)
    {
        // Os CHECK repetem no esquema o que o domínio já garante; a API é a única porta de entrada dos dados.
        entity.ToTable("empresas", tabela =>
        {
            tabela.HasCheckConstraint("CK_empresas_cnpj", "cnpj ~ '^[0-9A-Z]{12}[0-9]{2}$'");
            tabela.HasCheckConstraint("CK_empresas_razao_social", "btrim(razao_social) <> ''");
        });
        entity.HasKey(e => e.Id);

        entity.Property(e => e.Id)
            .HasColumnName("id");

        entity.Property(e => e.IdUsuario)
            .HasColumnName("id_usuario");

        entity.Property(e => e.Cnpj)
            .HasColumnName("cnpj")
            .HasConversion(cnpj => cnpj.Value, valor => (Cnpj)valor)
            .HasMaxLength(Documento.QuantidadeCaracteresCnpj);

        entity.Property(e => e.RazaoSocial)
            .HasColumnName("razao_social");

        // Última defesa só para o CNPJ repetido: a regra da EmpresasUsuario é pela raiz, comum à matriz e às filiais.
        entity.HasIndex(e => new { e.IdUsuario, e.Cnpj })
            .IsUnique();

        entity.HasOne<Usuario>()
            .WithMany()
            .HasForeignKey(e => e.IdUsuario)
            .OnDelete(DeleteBehavior.Cascade);

        entity.OwnsMany(e => e.Aliases, aliases =>
        {
            aliases.ToTable("aliases_empresas", tabela =>
                tabela.HasCheckConstraint("CK_aliases_empresas_texto_normalizado", "btrim(texto_normalizado) <> ''"));

            aliases.WithOwner()
                .HasForeignKey(ColunaIdEmpresa);

            aliases.Property<int>("id");
            aliases.HasKey("id");

            aliases.Property(a => a.TextoOriginal)
                .HasColumnName("texto_original");

            aliases.Property(a => a.TextoNormalizado)
                .HasColumnName("texto_normalizado");
        });

        entity.Navigation(e => e.Aliases)
            .HasField("_aliases")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        entity.OwnsMany(e => e.DevolucoesAporte, devolucoes =>
        {
            devolucoes.ToTable("devolucoes_aporte");

            devolucoes.WithOwner()
                .HasForeignKey(ColunaIdEmpresa);

            devolucoes.Property(d => d.Value)
                .HasColumnName("id_transacao");

            devolucoes.HasKey(ColunaIdEmpresa, nameof(DevolucaoAporte.Value));

            // Cascata, exceção entre agregados: a devolução marcada não tem sentido sem a transação.
            devolucoes.HasOne<TransacaoConta>()
                .WithMany()
                .HasForeignKey(d => d.Value)
                .OnDelete(DeleteBehavior.Cascade);
        });

        entity.Navigation(e => e.DevolucoesAporte)
            .HasField("_devolucoesAporte")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
