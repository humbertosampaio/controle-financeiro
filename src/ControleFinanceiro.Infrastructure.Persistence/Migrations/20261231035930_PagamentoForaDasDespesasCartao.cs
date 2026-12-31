using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ControleFinanceiro.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261231035930_PagamentoForaDasDespesasCartao : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // O pagamento gravado nas despesas do cartão não é convertido em PagamentoFatura: elas voltam a pendente, e a fatura
        // é paga de novo. Vem antes de a coluna sair, porque é ela que separa a parcela que a fatura pagou da que nasceu
        // paga, e antes do CHECK que proíbe a adiada paga.
        migrationBuilder.Sql("""
            UPDATE parcelas_despesa
               SET id_transacao_pagamento = NULL,
                   valor_pagamento_efetivo = NULL,
                   data_pagamento_efetiva = NULL,
                   status_pagamento = 0
             WHERE id_transacao_pagamento IS NOT NULL;

            UPDATE despesas
               SET id_transacao_pagamento = NULL,
                   valor_pagamento_efetivo = NULL,
                   data_pagamento_efetiva = NULL,
                   status_pagamento = 0
             WHERE tipo = 'adiada' AND status_pagamento = 1;
            """);

        // Por SQL porque foram criados assim: o id está em complex type, que o EF não aceita em FK nem em índice.
        migrationBuilder.Sql("""
            ALTER TABLE parcelas_despesa DROP CONSTRAINT "FK_parcelas_despesa_transacoes_id_transacao_pagamento";
            DROP INDEX "IX_parcelas_despesa_id_transacao_pagamento";
            """);

        // Só a simples guarda a transação do pagamento, e o IX_despesas_id_transacao_pagamento_simples já a cobre.
        migrationBuilder.Sql("""DROP INDEX "IX_despesas_id_transacao_pagamento";""");

        migrationBuilder.DropCheckConstraint(
            name: "CK_parcelas_despesa_paga_cobrada",
            table: "parcelas_despesa");

        migrationBuilder.DropCheckConstraint(
            name: "CK_parcelas_despesa_pagamento_transacao",
            table: "parcelas_despesa");

        migrationBuilder.DropCheckConstraint(
            name: "CK_despesas_adiada_paga_cobrada",
            table: "despesas");

        migrationBuilder.DropColumn(
            name: "id_transacao_pagamento",
            table: "parcelas_despesa");

        migrationBuilder.AddCheckConstraint(
            name: "CK_despesas_adiada_nunca_paga",
            table: "despesas",
            sql: "tipo <> 'adiada' OR status_pagamento <> 1");

        migrationBuilder.AddCheckConstraint(
            name: "CK_despesas_pagamento_transacao_so_simples",
            table: "despesas",
            sql: "id_transacao_pagamento IS NULL OR tipo = 'simples'");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_despesas_adiada_nunca_paga",
            table: "despesas");

        migrationBuilder.DropCheckConstraint(
            name: "CK_despesas_pagamento_transacao_so_simples",
            table: "despesas");

        migrationBuilder.AddColumn<Guid>(
            name: "id_transacao_pagamento",
            table: "parcelas_despesa",
            type: "uuid",
            nullable: true);

        // A coluna volta vazia: o Up não guarda qual saída pagou cada despesa.
        migrationBuilder.Sql("""
            ALTER TABLE parcelas_despesa
                ADD CONSTRAINT "FK_parcelas_despesa_transacoes_id_transacao_pagamento"
                FOREIGN KEY (id_transacao_pagamento) REFERENCES transacoes (id)
                DEFERRABLE INITIALLY DEFERRED;

            CREATE INDEX "IX_parcelas_despesa_id_transacao_pagamento" ON parcelas_despesa (id_transacao_pagamento);
            CREATE INDEX "IX_despesas_id_transacao_pagamento" ON despesas (id_transacao_pagamento);
            """);

        migrationBuilder.AddCheckConstraint(
            name: "CK_parcelas_despesa_paga_cobrada",
            table: "parcelas_despesa",
            sql: "id_transacao_pagamento IS NULL OR id_transacao_cobranca IS NOT NULL");

        migrationBuilder.AddCheckConstraint(
            name: "CK_parcelas_despesa_pagamento_transacao",
            table: "parcelas_despesa",
            sql: "id_transacao_pagamento IS NULL OR status_pagamento = 1");

        migrationBuilder.AddCheckConstraint(
            name: "CK_despesas_adiada_paga_cobrada",
            table: "despesas",
            sql: "tipo <> 'adiada' OR status_pagamento <> 1 OR id_transacao_cobranca IS NOT NULL");
    }
}
