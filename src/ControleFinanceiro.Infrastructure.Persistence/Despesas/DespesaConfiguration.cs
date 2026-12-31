using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ControleFinanceiro.Infrastructure.Persistence.Despesas;

/// <summary>
/// Uma tabela para toda a hierarquia (TPH), com o tipo na coluna <c>tipo</c>.
/// </summary>
internal sealed class DespesaConfiguration : IEntityTypeConfiguration<Despesa>
{
    internal const string TipoSimples = "simples";
    internal const string TipoAdiada = "adiada";
    internal const string TipoParcelada = "parcelada";

    public void Configure(EntityTypeBuilder<Despesa> entity)
    {
        // Os CHECK repetem no esquema o que o domínio já garante; a API é a única porta de entrada dos dados.
        entity.ToTable("despesas", tabela =>
        {
            tabela.HasCheckConstraint("CK_despesas_descricao", "btrim(descricao) <> ''");
            tabela.HasCheckConstraint("CK_despesas_valor_projetado", "valor_pagamento_projetado >= 0");
            tabela.HasCheckConstraint("CK_despesas_valor_efetivo", "valor_pagamento_efetivo >= 0");
            tabela.HasCheckConstraint(
                "CK_despesas_cartao",
                $"(tipo IN ('{TipoAdiada}', '{TipoParcelada}')) = (id_cartao IS NOT NULL)");
            tabela.HasCheckConstraint(
                "CK_despesas_pagamento",
                $"(status_pagamento = {StatusPagamento.Pago.Value}) = (data_pagamento_efetiva IS NOT NULL)");
            tabela.HasCheckConstraint(
                "CK_despesas_pagamento_valor_efetivo",
                $"(status_pagamento = {StatusPagamento.Pago.Value}) = (valor_pagamento_efetivo IS NOT NULL)");
            tabela.HasCheckConstraint(
                "CK_despesas_pagamento_transacao",
                $"id_transacao_pagamento IS NULL OR status_pagamento = {StatusPagamento.Pago.Value}");
            tabela.HasCheckConstraint(
                "CK_despesas_pagamento_transacao_so_simples",
                $"id_transacao_pagamento IS NULL OR tipo = '{TipoSimples}'");

            tabela.HasCheckConstraint(
                "CK_despesas_cobranca",
                "(id_transacao_cobranca IS NULL) = (valor_cobrado IS NULL)");
            tabela.HasCheckConstraint("CK_despesas_valor_cobrado", "valor_cobrado >= 0");
            tabela.HasCheckConstraint(
                "CK_despesas_cobranca_so_adiada",
                $"id_transacao_cobranca IS NULL OR tipo = '{TipoAdiada}'");

            // Quem diz que a adiada está paga é o PagamentoFatura.
            tabela.HasCheckConstraint(
                "CK_despesas_adiada_nunca_paga",
                $"tipo <> '{TipoAdiada}' OR status_pagamento <> {StatusPagamento.Pago.Value}");

            tabela.HasCheckConstraint(
                "CK_despesas_estorno_cobrada",
                "id_transacao_estorno IS NULL OR id_transacao_cobranca IS NOT NULL");
            tabela.HasCheckConstraint(
                "CK_despesas_estorno",
                $"(status_pagamento = {StatusPagamento.Estornado.Value}) = (id_transacao_estorno IS NOT NULL)");

            tabela.HasCheckConstraint(
                "CK_despesas_ligacao_recorrente_so_adiada",
                $"ligacao_recorrente IS NULL OR tipo = '{TipoAdiada}'");
            tabela.HasCheckConstraint(
                "CK_despesas_ligacao_recorrente",
                $"ligacao_recorrente IS NULL OR (ligacao_recorrente = {LigacaoRecorrente.Vigente.Value}) = (id_despesa_recorrente IS NOT NULL)");

            // Só a parcela é cancelada.
            tabela.HasCheckConstraint(
                "CK_despesas_nunca_cancelada",
                $"status_pagamento <> {StatusPagamento.Cancelado.Value}");

            // Nas linhas da parcelada, as duas colunas são nulas, e o CHECK com nulo passa.
            tabela.HasCheckConstraint(
                "CK_despesas_pagamento_mes",
                "mes_referencia = date_trunc('month', data_pagamento_projetada::timestamp)::date");
        });

        entity.HasDiscriminator<string>("tipo")
            .HasValue<DespesaSimples>(TipoSimples)
            .HasValue<DespesaAdiada>(TipoAdiada)
            .HasValue<DespesaParcelada>(TipoParcelada);

        entity.HasKey(d => d.Id);

        entity.Property(d => d.Id)
            .HasColumnName("id");

        entity.Property(d => d.IdUsuario)
            .HasColumnName("id_usuario");

        entity.HasOne<Usuario>()
            .WithMany()
            .HasForeignKey(d => d.IdUsuario)
            .OnDelete(DeleteBehavior.Cascade);

        entity.Property(d => d.IdBeneficiario)
            .HasColumnName("id_beneficiario");

        // NoAction, e não Restrict: no Postgres, o Restrict confere na hora e quebraria a exclusão em cascata do usuário,
        // que apaga o beneficiário, a categoria, o cartão, as recorrentes e as despesas no mesmo comando.
        entity.HasOne<Beneficiario>()
            .WithMany()
            .HasForeignKey(d => d.IdBeneficiario)
            .OnDelete(DeleteBehavior.NoAction);

        entity.Property(d => d.Descricao)
            .HasColumnName("descricao");

        entity.Property(d => d.IdCategoria)
            .HasColumnName("id_categoria");

        entity.HasOne<CategoriaDespesa>()
            .WithMany()
            .HasForeignKey(d => d.IdCategoria)
            .OnDelete(DeleteBehavior.NoAction);

        entity.Property(d => d.DataOcorrencia)
            .HasColumnName("data_ocorrencia");

        entity.Property(d => d.FormaPagamento)
            .HasColumnName("forma_pagamento");

        entity.Property(d => d.IdDespesaRecorrente)
            .HasColumnName("id_despesa_recorrente");

        entity.HasOne<DespesaRecorrente>()
            .WithMany()
            .HasForeignKey(d => d.IdDespesaRecorrente)
            .OnDelete(DeleteBehavior.NoAction);

        entity.OwnsMany(d => d.VinculosDesfeitos, desfeitos =>
        {
            desfeitos.ToTable("vinculos_desfeitos");

            desfeitos.WithOwner()
                .HasForeignKey("id_despesa");

            desfeitos.Property(v => v.Value)
                .HasColumnName("id_transacao");

            desfeitos.HasKey("id_despesa", nameof(VinculoDesfeito.Value));

            // Cascata, exceção entre agregados: o vínculo desfeito não tem sentido sem a transação.
            desfeitos.HasOne<Transacao>()
                .WithMany()
                .HasForeignKey(v => v.Value)
                .OnDelete(DeleteBehavior.Cascade);
        });

        entity.Navigation(d => d.VinculosDesfeitos)
            .HasField("_vinculosDesfeitos")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        entity.OwnsMany(d => d.VinculosAutomaticos, automaticos =>
        {
            automaticos.ToTable("vinculos_automaticos");

            automaticos.WithOwner()
                .HasForeignKey("id_despesa");

            automaticos.Property(v => v.IdTransacao)
                .HasColumnName("id_transacao");

            automaticos.HasKey("id_despesa", nameof(VinculoAutomatico.IdTransacao));

            automaticos.Property(v => v.Confianca)
                .HasColumnName("confianca");

            automaticos.Property(v => v.Criterios)
                .HasColumnName("criterios")
                .HasConversion(
                    criterios => criterios.Itens.Select(c => (int)c).ToArray(),
                    valores => (CriteriosSugestao)valores.Select(v => (CriterioSugestao)v).ToArray());

            automaticos.Property(v => v.RegistradoEm)
                .HasColumnName("registrado_em");

            // Cascata, exceção entre agregados: o registro do vínculo não tem sentido sem a transação.
            automaticos.HasOne<Transacao>()
                .WithMany()
                .HasForeignKey(v => v.IdTransacao)
                .OnDelete(DeleteBehavior.Cascade);
        });

        entity.Navigation(d => d.VinculosAutomaticos)
            .HasField("_vinculosAutomaticos")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
