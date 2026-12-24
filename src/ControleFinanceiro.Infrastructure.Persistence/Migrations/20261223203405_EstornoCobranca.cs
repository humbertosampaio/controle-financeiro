using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ControleFinanceiro.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261223203405_EstornoCobranca : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "id_transacao_estorno",
            table: "parcelas_despesa",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "id_transacao_estorno",
            table: "despesas",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "CK_parcelas_despesa_cancelada_sem_cobranca",
            table: "parcelas_despesa",
            sql: "status_pagamento <> 3 OR id_transacao_cobranca IS NULL");

        migrationBuilder.AddCheckConstraint(
            name: "CK_parcelas_despesa_estorno",
            table: "parcelas_despesa",
            sql: "(status_pagamento = 2) = (id_transacao_estorno IS NOT NULL)");

        migrationBuilder.AddCheckConstraint(
            name: "CK_parcelas_despesa_estorno_cobrada",
            table: "parcelas_despesa",
            sql: "id_transacao_estorno IS NULL OR id_transacao_cobranca IS NOT NULL");

        migrationBuilder.AddCheckConstraint(
            name: "CK_despesas_estorno",
            table: "despesas",
            sql: "(status_pagamento = 2) = (id_transacao_estorno IS NOT NULL)");

        migrationBuilder.AddCheckConstraint(
            name: "CK_despesas_estorno_cobrada",
            table: "despesas",
            sql: "id_transacao_estorno IS NULL OR id_transacao_cobranca IS NOT NULL");

        migrationBuilder.AddCheckConstraint(
            name: "CK_despesas_nunca_cancelada",
            table: "despesas",
            sql: "status_pagamento <> 3");

        // Por SQL porque o id está em complex type, com a FK adiada, como a da cobrança (migration CobrancaForaDoPagamento).
        // O índice único é a rede da regra do domínio: um estorno devolve uma cobrança só.
        migrationBuilder.Sql("""
            ALTER TABLE despesas
                ADD CONSTRAINT "FK_despesas_transacoes_id_transacao_estorno"
                FOREIGN KEY (id_transacao_estorno) REFERENCES transacoes (id)
                DEFERRABLE INITIALLY DEFERRED;

            ALTER TABLE parcelas_despesa
                ADD CONSTRAINT "FK_parcelas_despesa_transacoes_id_transacao_estorno"
                FOREIGN KEY (id_transacao_estorno) REFERENCES transacoes (id)
                DEFERRABLE INITIALLY DEFERRED;

            CREATE UNIQUE INDEX "IX_despesas_id_transacao_estorno" ON despesas (id_transacao_estorno);
            CREATE UNIQUE INDEX "IX_parcelas_despesa_id_transacao_estorno" ON parcelas_despesa (id_transacao_estorno);
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_parcelas_despesa_cancelada_sem_cobranca",
            table: "parcelas_despesa");

        migrationBuilder.DropCheckConstraint(
            name: "CK_parcelas_despesa_estorno",
            table: "parcelas_despesa");

        migrationBuilder.DropCheckConstraint(
            name: "CK_parcelas_despesa_estorno_cobrada",
            table: "parcelas_despesa");

        migrationBuilder.DropCheckConstraint(
            name: "CK_despesas_estorno",
            table: "despesas");

        migrationBuilder.DropCheckConstraint(
            name: "CK_despesas_estorno_cobrada",
            table: "despesas");

        migrationBuilder.DropCheckConstraint(
            name: "CK_despesas_nunca_cancelada",
            table: "despesas");

        // O estornado (2) e o cancelado (3) não existem antes desta migration: voltam a pendente, e a cobrança fica.
        migrationBuilder.Sql("""
            DROP INDEX "IX_parcelas_despesa_id_transacao_estorno";
            DROP INDEX "IX_despesas_id_transacao_estorno";
            ALTER TABLE parcelas_despesa DROP CONSTRAINT "FK_parcelas_despesa_transacoes_id_transacao_estorno";
            ALTER TABLE despesas DROP CONSTRAINT "FK_despesas_transacoes_id_transacao_estorno";

            UPDATE despesas SET status_pagamento = 0 WHERE status_pagamento IN (2, 3);
            UPDATE parcelas_despesa SET status_pagamento = 0 WHERE status_pagamento IN (2, 3);
            """);

        migrationBuilder.DropColumn(
            name: "id_transacao_estorno",
            table: "parcelas_despesa");

        migrationBuilder.DropColumn(
            name: "id_transacao_estorno",
            table: "despesas");
    }
}
